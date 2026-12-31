namespace Artoria.Anim;

/// <summary>
/// 一次剑击片段的规格：Spine 动画名、命中事件名（可空）、命中时点（秒）、片段总时长（秒）。
/// 2027-01-01 第二轮：战斗动作库切换为 Atlas 新版 29 段真实骨骼动画（assets/saber/atlas/100100.spine-json）。
///  · 新库是 Unity AnimationClip 经 model-maker 转出的纯骨骼动画：没有 animation_event，也没有 slot 显隐/变形轨道；
///    命中时点因此由“剑骨(joint_sword)世界角度变化率峰值 + 剑位移轨迹”标定（research\research\atlas_motion_report.txt）：
///      attack_b        1.900s  5007°/s @0.900s  回身由举剑竖劈到低位（原地，躯干最大位移 28 单位）
///      attack_a        1.700s  5094°/s @0.933s  回身回旋斩一周（躯干位移 70）
///      attack_a02      2.233s  7520°/s @0.650s  剑先向右前伸(0.60s x=+148 最远)再回摆；取 0.600s 为命中
///      attack_ex       2.467s  3709°/s @0.433s  蓄势→前倾横剑前指（0.45s 剑到位），随后保持并收招
///      spell02         2.300s  3856°/s @2.050s  原地举剑→下挥（无伤技能，只用于表现）
///  · 旧 7 段库（legacy，saber.spine-json）仍在缺失新库时回退；那时沿用原来的 ATTACK_HIT 事件与旧命中秒数。
///
/// 反击连击（一组 = 1/3/4 次独立攻击，每段仍是独立伤害）：
///  · 未强化：attack_b（回身竖劈）
///  · 风王结界 +：attack_b → attack_a → attack_a02  （竖劈 → 回旋斩 → 重斩终结）
///  · 风王结界 ++：attack_b → attack_a → attack_a02 → attack_ex （最后一击横剑前指收势）
///    新库所有 attack_* 的起始帧都是同一“战斗待机姿”、结束帧也回到同一“战斗待机姿”
///    （骨骼姿态距离 0.0–0.2 单位；与 wait 待机的距离是 60.7），所以上一段播完直接接下一段即可无缝衔接，
///    整组中间不再回到 wait，只有整组结束后才回待机。
/// </summary>
public sealed class ClipSpec
{
    /// <summary>Saber Spine 里的动画名。</summary>
    public string Clip { get; }

    /// <summary>Spine 动画事件名（animation_event 信号）；null 表示该片段没有可用的命中事件，只用时间轴。</summary>
    public string? HitEvent { get; }

    /// <summary>命中时点：动画自身时间（秒，1x 速度）。</summary>
    public float HitSeconds { get; }

    /// <summary>片段总时长（秒，1x 速度）；用于等待收招完成。</summary>
    public float Duration { get; }

    public ClipSpec(string clip, string? hitEvent, float hitSeconds, float duration)
    {
        Clip = clip;
        HitEvent = hitEvent;
        HitSeconds = hitSeconds;
        Duration = duration;
    }
}

/// <summary>阿尔托莉雅战斗动作目录（动画资源与战斗逻辑之间的唯一映射）。</summary>
public static class ArtoriaClips
{
    public const string EventAttackHit = "ATTACK_HIT";
    public const string EventNobleDamage = "USFGOActorBattleActionEvent";

    // ---- 旧库（7 段）规格：仅当新 Atlas 库文件缺失、SaberSpine 回退旧库时使用 ----
    public static readonly ClipSpec LegacyAttack = new(SaberSpine.LegacyAttack, EventAttackHit, 0.9333f, 1.7333f);
    public static readonly ClipSpec LegacyAttackEx = new(SaberSpine.LegacyAttackEx, EventAttackHit, 1.5f, 2.2f);
    public static readonly ClipSpec LegacySpell02 = new(SaberSpine.LegacySpell02, null, 1.0667f, 2.2f);
    public static readonly ClipSpec LegacySpell = new(SaberSpine.LegacySpell, null, 0.4667f, 1.9f);

    public static readonly ClipSpec Idle = new(SaberSpine.Idle, null, 0f, 0f);
    public static readonly ClipSpec Hurt = new(SaberSpine.Hurt, null, 0f, 0f);

    // ---- 新 Atlas 库规格（命中时点来自骨骼轨迹分析，见类注释）----
    /// <summary>普通攻击 / 连击第 1 击：attack_b（回身竖劈），命中 0.900s，总长 1.900s。</summary>
    public static readonly ClipSpec AtlasAttackB = new(SaberSpine.AttackB, null, 0.900f, 1.900f);

    /// <summary>连击第 2 击：attack_a（回身回旋斩），命中 0.933s，总长 1.700s。</summary>
    public static readonly ClipSpec AtlasAttackA = new(SaberSpine.AttackA, null, 0.933f, 1.700f);

    /// <summary>重击 / 连击第 3 击：attack_a02（大回旋重斩），命中 0.600s，总长 2.233s。</summary>
    public static readonly ClipSpec AtlasAttackA02 = new(SaberSpine.AttackA02, null, 0.600f, 2.2333f);

    /// <summary>连击第 4 击（风王结界 ++ 收尾）：attack_ex（蓄势→前倾横剑前指），命中 0.433s，总长 2.467s。</summary>
    public static readonly ClipSpec AtlasAttackEx = new(SaberSpine.AttackEx, null, 0.433f, 2.4667f);

    /// <summary>普通攻击（1 击反击 / 普通攻击牌）：attack_b。</summary>
    public static readonly ClipSpec Attack = SaberSpine.UsingAtlas ? AtlasAttackB : LegacyAttack;

    /// <summary>重击（风王铁槌）：重斩 attack_a02（旧库时为 fsm_attack_ex）。</summary>
    public static readonly ClipSpec AttackEx = SaberSpine.UsingAtlas ? AtlasAttackA02 : LegacyAttackEx;

    /// <summary>连击第 2 击：attack_a（旧库时沿用 spell02）。</summary>
    public static readonly ClipSpec ComboSecond = SaberSpine.UsingAtlas ? AtlasAttackA : LegacySpell02;

    /// <summary>连击第 4 击（旧库时沿用 fsm_attack_ex）。</summary>
    public static readonly ClipSpec ComboFourth = SaberSpine.UsingAtlas ? AtlasAttackEx : LegacyAttackEx;

    /// <summary>旧版三连击第二/第三剑（仅作历史常量保留，不再参与连击）。</summary>
    public static readonly ClipSpec Spell02 = LegacySpell02;
    public static readonly ClipSpec Spell = LegacySpell;

    /// <summary>宝具：新库由 treasureArms1..4 + np.geom 舞台驱动（见 ArtoriaAnim.PlayNobleAsync）；旧库为 NP_actor 17.5s。</summary>
    public static readonly ClipSpec Noble = new(SaberSpine.LegacyNoble, null, 12.2f, 17.5f);

    /// <summary>
    /// 反击剑技：一组反击的动画段数 = 独立攻击次数 = 伤害次数（三者一一对应）。
    ///  · 1 击：attack_b（回身竖劈）
    ///  · 3 击：attack_b → attack_a → attack_a02（竖劈 → 回旋斩 → 重斩终结）
    ///  · 4 击：再加 attack_ex（横剑前指收势）
    /// 全部动作的首帧/末帧都是同一“战斗待机姿”，段与段之间直接续接，中途不回待机。
    /// </summary>
    public static ClipSpec CounterClip(int hitIndex, int totalHits)
    {
        if (totalHits <= 1)
        {
            return Attack;
        }
        return hitIndex switch
        {
            0 => Attack,
            1 => ComboSecond,
            2 => AttackEx,
            _ => ComboFourth
        };
    }

    /// <summary>一组反击的总动画时长（用于启动/结束靠近位移的跨度）。</summary>
    public static float CounterDuration(int totalHits)
    {
        float sum = 0f;
        for (int i = 0; i < totalHits; i++)
        {
            sum += CounterClip(i, totalHits).Duration;
        }
        return sum;
    }
}
