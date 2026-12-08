using System;
using UnityEngine;

namespace DeepSpaceQoLSuite
{
    public class DeepSpaceQoLMod : IMod
    {
        private bool hooksRegistered;
        private GameObject runnerObject;

        public void Init(ModManifest manifest)
        {
            ModConfigStore.Init();
        }

        public void OnEnable()
        {
            if (!hooksRegistered)
            {
                ModHook.OnModItemDirectoryInit += HandleModItemDirectoryInit;
                ModHook.OnCreateTooltipLate += AppraisalAndFakeDetector.OnCreateTooltipLate;
                ModHook.OnGoingSleepEarly += IndustryAutomationEngine.OnGoingSleepEarly;
                ModHook.OnWakingUpLate += IndustryAutomationEngine.OnWakingUpLate;
                ModHook.OnGameLoadedLate += HandleGameLoadedLate;
                hooksRegistered = true;
            }

            // 如果 ModItemDirectory 已经就绪，立即补充注册，确保热启用也立即可用
            try
            {
                var modDir = UnityEngine.Object.FindObjectOfType<ModItemDirectory>();
                if (modDir != null)
                {
                    HandleModItemDirectoryInit(modDir);
                }
            }
            catch { }

            if (runnerObject == null)
            {
                runnerObject = new GameObject("DeepSpaceQoLSuite_HotkeyRunner");
                UnityEngine.Object.DontDestroyOnLoad(runnerObject);
                runnerObject.AddComponent<HotkeyRunner>();
            }
        }

        public void OnDisable()
        {
            if (hooksRegistered)
            {
                ModHook.OnModItemDirectoryInit -= HandleModItemDirectoryInit;
                ModHook.OnCreateTooltipLate -= AppraisalAndFakeDetector.OnCreateTooltipLate;
                ModHook.OnGoingSleepEarly -= IndustryAutomationEngine.OnGoingSleepEarly;
                ModHook.OnWakingUpLate -= IndustryAutomationEngine.OnWakingUpLate;
                ModHook.OnGameLoadedLate -= HandleGameLoadedLate;
                hooksRegistered = false;
            }

            ControlPanelUI.Close();
            AugDetector.ResetAutoScanTracker();

            if (runnerObject != null)
            {
                UnityEngine.Object.Destroy(runnerObject);
                runnerObject = null;
            }
        }

        private static void HandleModItemDirectoryInit(ModItemDirectory dir)
        {
            MegaSmugglerBay.Register(dir);
            IndustryAutomationEngine.Register(dir);
            SmartProductionEngine.Register(dir);
        }

        private static void HandleGameLoadedLate()
        {
            AugDetector.ResetAutoScanTracker();
            // 不在读档时强制塞物品破坏原仓库，只给一条轻提示告诉玩家快捷键
            ModHelper.Delay(ModConfigStore.MOD_ID, 1.5f, () =>
            {
                AppraisalAndFakeDetector.Notify("深空全能助手 v2.1 已就绪：F5改造人 | F6鉴定 | F7选货/拾荒 | F8总控 | F9整理 | F10联产 | F11拾荒", GeneralHelper.COLOR_GREEN);
            });
        }
    }

    internal class HotkeyRunner : MonoBehaviour
    {
        private void Update()
        {
            // 仅在进入商店存档后响应快捷键；正在输入文字时绝不误触发
            if (!PlayerStore.IsInstanceExist()) return;
            if (EmporiumEntry.Instance == null) return;

            // 若开启了“顾客进店自动识别改造人”，新顾客抵达时自动触发
            AugDetector.TickAutoScan();

            bool isTyping = false;
            try { isTyping = StoreUIManager.IsAnyTyping(); } catch { }

            // 在鉴定界面时允许按 F6 一键填值/鉴定（即使输入框已聚焦）
            if (Input.GetKeyDown(KeyCode.F6))
            {
                AppraisalAndFakeDetector.RunOneClickInspect(false);
                return;
            }

            if (isTyping) return;

            if (Input.GetKeyDown(KeyCode.F5))
            {
                AugDetector.ScanCurrentClient(true);
            }
            else if (Input.GetKeyDown(KeyCode.F7))
            {
                if (ScavengeOptimizer.IsInScavengeContext())
                    ScavengeOptimizer.PackMaxValueLoot();
                else
                    CustomerMatcher.AutoSelectBestForClient(false);
            }
            else if (Input.GetKeyDown(KeyCode.F8))
            {
                ControlPanelUI.Toggle();
            }
            else if (Input.GetKeyDown(KeyCode.F9))
            {
                SmartSortEngine.SmartSortContext();
            }
            else if (Input.GetKeyDown(KeyCode.F10))
            {
                SmartProductionEngine.RunAllSmartProduction(true);
            }
            else if (Input.GetKeyDown(KeyCode.F11))
            {
                ScavengeOptimizer.PackMaxValueLoot();
            }
        }
    }
}
