namespace Artoria.Anim;

/// <summary>
/// 一次剑击片段的规格：Spine 动画名、命中事件名（可空）、命中时点（秒）、片段总时长（秒）。
/// 命中时点来自参考模组 saber.spine-json 的动画事件/关键帧时间轴：
///  · attack_b     总长 1.733s，ATTACK_HIT 事件 @0.933s（与 FateMesh ef_slash_51_b03_M 斩击特效同帧）
///  · fsm_attack_ex 总长 2.200s，ATTACK_HIT 事件 @1.500s（与 ef_slash_51_ex04_M 同帧）
///  · spell02      总长 2.200s，无 ATTACK_HIT；斩击特效 s03 @0.467s、s04 @1.067s，取最后斩击 s04 为命中
///  · spell        总长 1.900s，无 ATTACK_HIT；斩击特效 s01 @0.467s
///  · NP_actor     总长 17.500s；FGO 原始结算事件 USFGOActorBattleActionEvent(Actor/Damage) @12.200s
///                （此前 10.159 beam_light、11.681 enemy_beam、12.100 target Hit）；取 12.200s 为伤害节点。
/// 换成新版社区动作库时只改这里的 Clip 名与命中时点即可，战斗逻辑（CounterPhase / 卡牌）只依赖 ClipSpec 与异步命中原语。
/// </summary>
public sealed class ClipSpec
{
    /// <summary>Saber Spine 里的动画名（见 SaberSpine 常量）。</summary>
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

    public static readonly ClipSpec Idle = new(SaberSpine.Idle, null, 0f, 0f);
    public static readonly ClipSpec Hurt = new(SaberSpine.Hurt, null, 0f, 0f);

    /// <summary>普通攻击：attack_b，命中 0.933s，总长 1.733s。</summary>
    public static readonly ClipSpec Attack = new(SaberSpine.Attack, EventAttackHit, 0.9333f, 1.7333f);

    /// <summary>风王铁槌 / 强力终结：fsm_attack_ex，命中 1.5s，总长 2.2s。</summary>
    public static readonly ClipSpec AttackEx = new(SaberSpine.AttackEx, EventAttackHit, 1.5f, 2.2f);

    /// <summary>三连击第二剑：spell02，命中 1.0667s（最后斩击 s04），总长 2.2s。</summary>
    public static readonly ClipSpec Spell02 = new(SaberSpine.Spell02, null, 1.0667f, 2.2f);

    /// <summary>三连击第三剑：spell，命中 0.4667s（斩击 s01），总长 1.9s。</summary>
    public static readonly ClipSpec Spell = new(SaberSpine.Spell, null, 0.4667f, 1.9f);

    /// <summary>宝具：NP_actor 完整 17.5s，伤害节点 12.2s。</summary>
    public static readonly ClipSpec Noble = new(SaberSpine.Noble, null, 12.2f, 17.5f);

    /// <summary>
    /// 反击剑技：一组反击的动画段数 = 独立攻击次数 = 伤害次数（三者一一对应）。
    ///  · 未强化 / 没有风王结界：1 剑（attack_b）
    ///  · 风王结界 +：三连击（attack_b → spell02 → spell）
    ///  · 风王结界 ++：三连击 + 第四击收尾（fsm_attack_ex）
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
            1 => Spell02,
            2 => Spell,
            _ => AttackEx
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
