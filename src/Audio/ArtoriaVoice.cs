using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Artoria.Anim;
using Godot;

namespace Artoria.Audio;

/// <summary>
/// 阿尔托莉雅语音播放器（纯表现层，2027-01-01 第三轮新增）。
///
/// 资源：模组目录 assets/saber/voice/*.mp3（用户收集的语音原文件）+ voice.json（可编辑的事件 → 语音映射）。
///  · 事件键：attack（普通攻击 / 风王铁槌等主动剑击）、counter（反击连击）、hit（受击）、skill（技能 / 防御等卡牌表现）、
///    noble（Excalibur 宝具）、death（死亡）、battle_start（战斗开始）、victory（战斗胜利）。
///  · 每次播放从该类别的候选列表里随机抽一条，并避开上一次抽到的那条（不连续重复）；同类别 300ms 内的重复调用去抖。
///  · 同一时刻只保留一条语音：新语音默认打断并替换旧语音（voice.json 的 interrupt=false 可改为不打断）。
///  · 总线默认 "SFX"（跟随游戏音效音量设置；总线不存在时回退 "Master"），volumeDb 可追加增益。
///  · 配置热更新：voice.json 修改时间变化后下次播放/查询自动重读；音频流解码后按文件名缓存（同名文件替换需重启游戏）。
///  · 任何异常都在内部吞掉并只写 ANIM_TRACE 日志，绝不影响战斗结算；配置/资源缺失时静默禁用。
/// </summary>
internal static class ArtoriaVoice
{
    public const string Attack = "attack";
    public const string Counter = "counter";
    public const string Hit = "hit";
    public const string Skill = "skill";
    public const string Noble = "noble";
    public const string Death = "death";
    public const string BattleStart = "battle_start";
    public const string Victory = "victory";

    /// <summary>同类别重复触发的去抖窗口（毫秒）。</summary>
    private const ulong SameCategoryDebounceMs = 300;

    private sealed class Config
    {
        [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
        [JsonPropertyName("volumeDb")] public float VolumeDb { get; set; }
        [JsonPropertyName("bus")] public string Bus { get; set; } = "SFX";
        [JsonPropertyName("interrupt")] public bool Interrupt { get; set; } = true;
        [JsonPropertyName("categories")] public Dictionary<string, string[]>? Categories { get; set; }
    }

    private static readonly object Gate = new object();
    private static Config? _config;
    private static DateTime _configStampUtc;
    private static bool _configLoaded;
    private static bool _configAnnounced;
    private static readonly Dictionary<string, AudioStream?> Streams = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, int> LastPick = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, ulong> LastPlayMs = new(StringComparer.OrdinalIgnoreCase);
    private static AudioStreamPlayer? _current;

    private static string VoiceDir
    {
        get
        {
            try
            {
                return Path.Combine(SaberSpine.ModDirectory(), "assets", "saber", "voice");
            }
            catch
            {
                return "";
            }
        }
    }

    private static Config? LoadConfig()
    {
        try
        {
            string dir = VoiceDir;
            if (string.IsNullOrEmpty(dir))
            {
                return null;
            }
            string path = Path.Combine(dir, "voice.json");
            if (!File.Exists(path))
            {
                if (!_configLoaded)
                {
                    _configLoaded = true;
                    Trace("CONFIG-MISSING " + path);
                }
                _config = null;
                return null;
            }
            DateTime stamp = File.GetLastWriteTimeUtc(path);
            if (_configLoaded && _config != null && stamp == _configStampUtc)
            {
                return _config;
            }
            var opts = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            };
            Config? cfg = JsonSerializer.Deserialize<Config>(File.ReadAllText(path, Encoding.UTF8), opts);
            _config = cfg;
            _configStampUtc = stamp;
            _configLoaded = true;
            if (!_configAnnounced && cfg != null)
            {
                _configAnnounced = true;
                Trace($"VOICE-CONFIG loaded path={path} enabled={cfg.Enabled} categories={cfg.Categories?.Count ?? 0}");
            }
            return cfg;
        }
        catch (Exception ex)
        {
            Trace($"VOICE-CONFIG-ERROR {ex.GetType().Name}: {ex.Message}");
            return null;
        }
    }

    private static void Trace(string message)
    {
        try
        {
            ArtoriaAnim.Trace(message);
        }
        catch
        {
            // 追踪失败不得影响游戏。
        }
    }

    /// <summary>
    /// 播放一个事件类别的语音（见类注释）。category 为 voice.json 中 categories 的键；不存在 / 已禁用 / 无可用文件时静默返回。
    /// </summary>
    public static void Play(string category)
    {
        try
        {
            if (string.IsNullOrEmpty(category))
            {
                return;
            }
            Config? cfg;
            lock (Gate)
            {
                cfg = LoadConfig();
            }
            if (cfg == null || !cfg.Enabled || cfg.Categories == null)
            {
                return;
            }
            if (!cfg.Categories.TryGetValue(category, out string[]? names) || names == null || names.Length == 0)
            {
                return;
            }
            string dir = VoiceDir;
            if (string.IsNullOrEmpty(dir))
            {
                return;
            }
            var available = new List<string>();
            foreach (string raw in names)
            {
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }
                string candidate = raw.Trim();
                string full = Path.Combine(dir, candidate);
                if (File.Exists(full))
                {
                    available.Add(candidate);
                }
            }
            if (available.Count == 0)
            {
                Trace($"VOICE-NOFILE category={category} configured={names.Length}");
                return;
            }
            ulong now = Time.GetTicksMsec();
            if (LastPlayMs.TryGetValue(category, out ulong lastMs) && now >= lastMs && now - lastMs < SameCategoryDebounceMs)
            {
                return;
            }
            Node? root = (Engine.GetMainLoop() as SceneTree)?.Root;
            if (root == null || !GodotObject.IsInstanceValid(root))
            {
                return;
            }
            AudioStreamPlayer? previous = _current;
            bool previousPlaying = previous != null && GodotObject.IsInstanceValid(previous) && previous.Playing;
            if (previousPlaying && !cfg.Interrupt)
            {
                return;
            }
            string name = available[Pick(category, available.Count)];
            AudioStream? stream = GetStream(dir, name);
            if (stream == null)
            {
                Trace($"VOICE-LOADFAIL category={category} file={name}");
                return;
            }
            LastPlayMs[category] = now;
            if (previous != null && GodotObject.IsInstanceValid(previous))
            {
                try
                {
                    previous.Stop();
                    previous.QueueFree();
                }
                catch
                {
                    // 旧播放器可能已在场景切换时被释放。
                }
            }
            _current = null;
            string bus = string.IsNullOrWhiteSpace(cfg.Bus) ? "SFX" : cfg.Bus.Trim();
            if (AudioServer.GetBusIndex(new StringName(bus)) < 0)
            {
                bus = "Master";
            }
            var player = new AudioStreamPlayer
            {
                Name = "ArtoriaVoicePlayer",
                Stream = stream,
                VolumeDb = cfg.VolumeDb,
                Bus = bus,
                ProcessMode = Node.ProcessModeEnum.Always
            };
            root.AddChild(player);
            player.Finished += () =>
            {
                try
                {
                    if (ReferenceEquals(_current, player))
                    {
                        _current = null;
                    }
                    if (GodotObject.IsInstanceValid(player))
                    {
                        player.QueueFree();
                    }
                }
                catch
                {
                    // 节点可能已随场景释放。
                }
            };
            _current = player;
            player.Play();
            Trace($"VOICE play category={category} file={name} bus={bus} candidates={available.Count} len={stream.GetLength():0.##}s volumeDb={cfg.VolumeDb:0.#}");
        }
        catch (Exception ex)
        {
            Trace($"VOICE-FAIL category={category} {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>停止当前语音（仅调试/清理用）。</summary>
    public static void Stop()
    {
        try
        {
            AudioStreamPlayer? p = _current;
            _current = null;
            if (p != null && GodotObject.IsInstanceValid(p))
            {
                p.Stop();
                p.QueueFree();
            }
        }
        catch
        {
            // ignore
        }
    }

    private static int Pick(string category, int count)
    {
        if (count <= 1)
        {
            return 0;
        }
        int last;
        LastPick.TryGetValue(category, out last);
        int pick = Random.Shared.Next(count);
        if (pick == last)
        {
            pick = (pick + 1) % count; // 保证不与上一次抽到的那条连续重复。
        }
        LastPick[category] = pick;
        return pick;
    }

    private static AudioStream? GetStream(string dir, string name)
    {
        lock (Gate)
        {
            if (Streams.TryGetValue(name, out AudioStream? cached))
            {
                return cached;
            }
            string full = Path.Combine(dir, name);
            AudioStream? stream = null;
            if (File.Exists(full))
            {
                try
                {
                    stream = AudioStreamMP3.LoadFromFile(full);
                }
                catch (Exception ex)
                {
                    Trace($"VOICE-DECODE-ERROR file={name} {ex.GetType().Name}: {ex.Message}");
                    stream = null;
                }
            }
            Streams[name] = stream;
            return stream;
        }
    }

    /// <summary>调试摘要（artoria voice 命令 / 日志）：开关、总线与每个类别的可用文件数。</summary>
    public static string Describe()
    {
        try
        {
            Config? cfg;
            lock (Gate)
            {
                cfg = LoadConfig();
            }
            string dir = VoiceDir;
            if (cfg == null)
            {
                return $"VOICE config=missing-or-invalid dir={dir}";
            }
            var sb = new StringBuilder();
            sb.Append($"VOICE enabled={cfg.Enabled} volumeDb={cfg.VolumeDb:0.#} bus={cfg.Bus} interrupt={cfg.Interrupt} dir={dir}");
            if (cfg.Categories != null)
            {
                foreach (KeyValuePair<string, string[]> kv in cfg.Categories)
                {
                    int ok = 0;
                    if (kv.Value != null)
                    {
                        foreach (string n in kv.Value)
                        {
                            if (!string.IsNullOrWhiteSpace(n) && File.Exists(Path.Combine(dir, n.Trim())))
                            {
                                ok++;
                            }
                        }
                    }
                    sb.Append($" {kv.Key}={ok}/{kv.Value?.Length ?? 0}");
                }
            }
            return sb.ToString();
        }
        catch (Exception ex)
        {
            return "VOICE describe failed: " + ex.Message;
        }
    }
}
