using System;
using System.Reflection;
using UnityEngine;

namespace MOD_DRVmqs
{
    /// <summary>
    /// 云岚仙缘 · 管线测试模组（模组编辑器工程：ModProject_DRVmqs）
    /// 命名空间必须与 ModData.cache 的 modNamespace 一致（MOD_DRVmqs），
    /// 程序集名也必须一致（MOD_DRVmqs.dll），否则游戏加载失败。
    /// </summary>
    public class ModMain
    {
        private TimerCoroutine corUpdate;
        private static HarmonyLib.Harmony harmony;
        private int heartbeats;

        /// <summary>
        /// MOD 初始化，进入游戏时调用（官方模板入口）
        /// </summary>
        public void Init()
        {
            // 补丁装载方式与官方模板保持一致（当前无补丁，PatchAll 为空操作）
            if (harmony != null)
            {
                harmony.UnpatchSelf();
                harmony = null;
            }
            harmony = new HarmonyLib.Harmony("MOD_DRVmqs");
            harmony.PatchAll(Assembly.GetExecutingAssembly());

            // 游戏内浮动提示（右下角），证明模组在游戏里活了
            try
            {
                UITipItem.AddTip("云岚仙缘 · 管线测试已加载");
            }
            catch (Exception e)
            {
                Debug.Log("[云岚仙缘] 提示失败: " + e.Message);
            }

            // 每 60 帧一次心跳，验证帧回调链路（g.timer）
            heartbeats = 0;
            corUpdate = g.timer.Frame(new Action(OnUpdate), 60, true);

            Debug.Log("[云岚仙缘] MOD_DRVmqs Init 完成，管线测试运行中");
        }

        private void OnUpdate()
        {
            heartbeats++;
            if (heartbeats == 1)
            {
                Debug.Log("[云岚仙缘] 帧回调心跳 OK");
            }
        }

        /// <summary>
        /// MOD 销毁，回到主界面时调用
        /// </summary>
        public void Destroy()
        {
            if (corUpdate != null)
            {
                g.timer.Stop(corUpdate);
                corUpdate = null;
            }
            if (harmony != null)
            {
                harmony.UnpatchSelf();
                harmony = null;
            }
            Debug.Log("[云岚仙缘] MOD_DRVmqs 已卸载");
        }
    }
}
