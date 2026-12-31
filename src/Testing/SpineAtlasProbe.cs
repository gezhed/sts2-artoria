using System;
using System.IO;
using Godot;

namespace Artoria.Testing;

/// <summary>
/// 调试（仅控制台命令 `artoria spinetest` 调用，正常游玩不执行）：
/// 用游戏内置的 spine-godot 运行时尝试加载由 model-maker 从 Atlas Unity 模型包导出的 Spine 4.3.23 工程。
/// 只验证“能不能加载/实例化”，不改动任何游戏状态。
/// </summary>
internal static class SpineAtlasProbe
{
    public static string Run(string atlasPath, string jsonPath)
    {
        var log = new System.Text.StringBuilder();
        try
        {
            var atlas = (GodotObject)ClassDB.Instantiate("SpineAtlasResource");
            int a = atlas.Call("load_from_atlas_file", atlasPath).AsInt32();
            log.Append("atlasLoad=").Append(a);
            var file = (GodotObject)ClassDB.Instantiate("SpineSkeletonFileResource");
            int f = file.Call("load_from_file", jsonPath).AsInt32();
            log.Append(" skeletonLoad=").Append(f);
            if (a == 0 && f == 0)
            {
                var data = (GodotObject)ClassDB.Instantiate("SpineSkeletonDataResource");
                data.Set("atlas_res", (Variant)atlas);
                data.Set("skeleton_file_res", (Variant)file);
                bool ready = data.Call("is_skeleton_data_loaded").AsBool();
                log.Append(" dataReady=").Append(ready);
                if (ready)
                {
                    var actor = (GodotObject)ClassDB.Instantiate("SpineSprite");
                    if (actor is Node2D node)
                    {
                        node.Name = "ArtoriaProbeSpine";
                        node.Call("set_skeleton_data_res", (Variant)data);
                    }
                    log.Append(" sprite=").Append(actor != null);
                    if (actor != null)
                    {
                        try
                        {
                            Variant sk = actor.Call("get_skeleton");
                            log.Append(" get_skeleton=").Append(sk.VariantType);
                        }
                        catch (Exception ex)
                        {
                            log.Append(" get_skeleton=ERR(").Append(ex.GetType().Name).Append(')');
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            log.Append(" EX ").Append(ex.GetType().Name).Append(": ").Append(ex.Message);
        }
        string r = log.ToString();
        ModEntry.Logger.Info("[Artoria] ARTORIA_SPINE_TEST " + r, 1);
        try
        {
            File.WriteAllText(@"D:\AI\work\ArtoriaTests\spinetest_result.txt", r);
        }
        catch
        {
            // 测试输出目录不可写时忽略。
        }
        return r;
    }
}
