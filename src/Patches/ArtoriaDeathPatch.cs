using Artoria.Anim;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace Artoria.Patches;

/// <summary>
/// 阿尔托莉雅的动画触发补丁（纯表现层保护 + 死亡表现）：
///  · Prefix：宝具演出进行中（ArtoriaAnim.ShouldSwallowTrigger）时吞掉除 Dead / 宝具自身触发之外的所有 SetAnimationTrigger，
///    避免受击、普通技能（Cast/PowerUp/自定义 spell/spell02）或其它动画覆盖正在播放的 NP_actor。
///    只对挂着 ArtoriaSaberSpine 的阿尔托莉雅视觉生效，不影响其他角色；不修改任何血量、死亡判定、战斗流程。
///  · Postfix：把触发通知给 ArtoriaAnim（Dead 真正终止宝具演出；普通触发取消位移归位）；
///    Saber 的 FGO 动画集没有 die 动画，收到原版 "Dead" 触发时对 Saber 的 SpineSprite 做一个 0.5 秒倾斜倒下补间。
/// </summary>
[HarmonyPatch(typeof(NCreature), nameof(NCreature.SetAnimationTrigger))]
internal static class ArtoriaDeathPatch
{
    [HarmonyPrefix]
    private static bool Prefix(NCreature __instance, string trigger)
    {
        try
        {
            if (__instance != null && ArtoriaAnim.ShouldSwallowTrigger(__instance, trigger))
            {
                return false; // 宝具演出中：跳过原版动画切换，保留 NP_actor（死亡 Dead 不会被吞）
            }
        }
        catch
        {
            // 表现层异常不得影响战斗流程。
        }
        return true;
    }

    [HarmonyPostfix]
    private static void Postfix(NCreature __instance, string trigger)
    {
        try
        {
            if (__instance == null)
            {
                return;
            }
            // 表现层通知：Dead 终止宝具演出并取消位移归位；宝具期间不清演出状态；其它普通触发取消位移归位。
            ArtoriaAnim.NotifyExternalTrigger(__instance, trigger);
            if (__instance.Visuals == null)
            {
                return;
            }
            Node2D? sabre = __instance.Visuals.FindChild("ArtoriaSaberSpine", true, false) as Node2D;
            if (sabre == null || !GodotObject.IsInstanceValid(sabre))
            {
                return;
            }
            if (trigger == "Dead")
            {
                Tween tween = sabre.CreateTween();
                tween.SetParallel(true);
                tween.TweenProperty(sabre, "rotation", Mathf.DegToRad(78.0), 0.5)
                    .SetTrans(Tween.TransitionType.Cubic)
                    .SetEase(Tween.EaseType.Out);
                tween.TweenProperty(sabre, "position", SaberSpine.HomePosition + new Vector2(0f, 22f), 0.5)
                    .SetTrans(Tween.TransitionType.Cubic)
                    .SetEase(Tween.EaseType.Out);
            }
            else if (trigger == "Idle" || trigger == "Revive")
            {
                if (!Mathf.IsZeroApprox(sabre.Rotation))
                {
                    sabre.Rotation = 0f;
                }
                if (sabre.Position != SaberSpine.HomePosition)
                {
                    sabre.Position = SaberSpine.HomePosition;
                }
            }
        }
        catch
        {
            // 表现层异常不得影响战斗流程。
        }
    }
}
