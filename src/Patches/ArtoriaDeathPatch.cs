using Artoria.Anim;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace Artoria.Patches;

/// <summary>
/// 阿尔托莉雅的死亡表现适配（纯表现层）：
/// Saber 的 FGO 动画集（stand/hurt/attack_b/spell/spell02/fsm_attack_ex/NP_actor）没有 die 动画，
/// 动画器用 hurt 定格作为替代；这里再在收到原版 "Dead" 触发时，对 Saber 的 SpineSprite 做一个
/// 0.5 秒的倾斜倒下补间（绕脚底顺时针倒约 78°并略下移），让死亡表现更像「倒下」。
/// 只对挂着 ArtoriaSaberSpine 的阿尔托莉雅视觉生效，不影响铁甲战士或其他角色；
/// 不修改任何血量、死亡判定、战斗流程。
/// </summary>
[HarmonyPatch(typeof(NCreature), nameof(NCreature.SetAnimationTrigger))]
internal static class ArtoriaDeathPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCreature __instance, string trigger)
    {
        try
        {
            if (__instance == null)
            {
                return;
            }
            // 先让表现层处理动画切换：非攻击型触发（Idle/Hit/Dead/Revive/Cast/PowerUp/自定义技能等）
            // 会取消攻击位移并把立绘放回原位，并清除宝具「演出中」标记；攻击型触发的位移由 ArtoriaAnim 自己启动。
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
                tween.TweenProperty(sabre, "position", new Vector2(0f, 22f), 0.5)
                    .SetTrans(Tween.TransitionType.Cubic)
                    .SetEase(Tween.EaseType.Out);
            }
            else if (trigger == "Idle" || trigger == "Revive")
            {
                if (!Mathf.IsZeroApprox(sabre.Rotation))
                {
                    sabre.Rotation = 0f;
                }
                if (sabre.Position != Vector2.Zero)
                {
                    sabre.Position = Vector2.Zero;
                }
            }
        }
        catch
        {
            // 表现层异常不得影响战斗流程。
        }
    }
}
