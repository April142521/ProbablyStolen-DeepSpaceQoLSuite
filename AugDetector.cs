using System;
using UnityEngine;

namespace DeepSpaceQoLSuite
{
    /// <summary>
    /// 一键识别改造人 (Aug) 模块：
    /// - 按 F5 或点击面板按钮一键扫描当前到店顾客，同步设置原版 client.isAugScanned = true
    /// - 精准显示改造人伪装等级 (Tier 1~4)、动作破绽 (僵直/抽搐) 以及当前站内改造人渗透度
    /// - 可选开启“顾客进店自动识别改造人”以及“顺带提示通缉犯（含隐蔽通缉犯）”
    /// </summary>
    public static class AugDetector
    {
        public struct AugScanReport
        {
            public bool HasClient;
            public string ClientName;
            public bool IsAug;
            public int AugTier;
            public StoreClient.AugIdleTell IdleTell;
            public bool AlreadyScanned;
            public bool IsWanted;
            public bool IsStealthWanted;
            public string WantedRealName;
            public int ReportReward;
            public int AugPresence;
            public bool IsSecurity;
        }

        private static StoreClientInstance lastAutoScannedInstance;

        public static void ResetAutoScanTracker()
        {
            lastAutoScannedInstance = null;
        }

        public static AugScanReport InspectCurrentClient()
        {
            var rep = new AugScanReport();
            if (!PlayerStore.IsInstanceExist()) return rep;

            rep.AugPresence = PlayerStore.Instance.augPresence;
            var inst = PlayerStore.Instance.currentClientInstance;
            if (inst == null) return rep;

            var client = inst.GetClientBlueprint();
            if (client == null) return rep;

            rep.HasClient = true;
            rep.ClientName = string.IsNullOrEmpty(client.displayName) ? client.identifier : client.displayName;
            rep.IsAug = client.isAug;
            rep.AugTier = client.augTier;
            rep.IdleTell = client.augIdleTell;
            rep.AlreadyScanned = client.isAugScanned;
            rep.IsSecurity = client.isSecurity;

            try { rep.IsWanted = client.IsWanted(); } catch { rep.IsWanted = client.isWanted; }
            rep.IsStealthWanted = client.isStealthWanted;
            rep.WantedRealName = client.realName;
            rep.ReportReward = client.reportReward;

            return rep;
        }

        public static string FormatIdleTell(StoreClient.AugIdleTell tell)
        {
            switch (tell)
            {
                case StoreClient.AugIdleTell.Freeze: return "异常僵直";
                case StoreClient.AugIdleTell.Seizure: return "肢体抽搐";
                case StoreClient.AugIdleTell.Normal: return "高度拟人";
                default: return "默认";
            }
        }

        /// <summary>
        /// 一键扫描当前到店顾客是否为改造人（同步触发原版扫描状态与音效）
        /// </summary>
        public static string ScanCurrentClient(bool playAudio = true)
        {
            if (!PlayerStore.IsInstanceExist() || PlayerStore.Instance.currentClientInstance == null)
            {
                string noneMsg = "当前柜台前没有顾客可供扫描";
                AppraisalAndFakeDetector.Notify(noneMsg, GeneralHelper.COLOR_ORANGE);
                return noneMsg;
            }

            var inst = PlayerStore.Instance.currentClientInstance;
            var client = inst.GetClientBlueprint();
            if (client == null)
            {
                string errMsg = "无法读取当前顾客档案";
                AppraisalAndFakeDetector.Notify(errMsg, GeneralHelper.COLOR_ORANGE);
                return errMsg;
            }

            // 同步原生扫描标记，与原版 AugScanner 完全兼容
            client.isAugScanned = true;
            lastAutoScannedInstance = inst;

            var rep = InspectCurrentClient();
            bool showWanted = ModConfigStore.AugDetectShowWanted == null || ModConfigStore.AugDetectShowWanted.Value;

            if (playAudio)
            {
                try
                {
                    if (rep.IsAug)
                    {
                        if (EmporiumAudioPlayer.Instance != null && EmporiumAudioPlayer.Instance.alarm2 != null)
                            EmporiumAudioPlayer.Instance.alarm2.Play();
                    }
                    else
                    {
                        AudioManager.Instance?.Play("PING_SONAR");
                    }
                }
                catch { }
            }

            string wantedSuffix = "";
            if (showWanted && rep.IsWanted)
            {
                string real = !string.IsNullOrEmpty(rep.WantedRealName) ? $"({rep.WantedRealName})" : "";
                string stealth = rep.IsStealthWanted ? "隐蔽" : "";
                wantedSuffix = $" | [!] {stealth}通缉犯{real} 赏金:{rep.ReportReward}Cr";
            }

            if (rep.IsAug)
            {
                string tierText = rep.AugTier > 0 ? $"T{rep.AugTier}" : "改造体";
                string tellText = FormatIdleTell(rep.IdleTell);
                string msg = $"[警告：改造人!] {rep.ClientName} — 等级:{tierText} | 特征:{tellText} | 渗透度:{rep.AugPresence}%{wantedSuffix}";
                AppraisalAndFakeDetector.Notify(msg, GeneralHelper.COLOR_RED);
                return msg;
            }
            else
            {
                string msg = $"[安全：正常人类] {rep.ClientName} (非改造人){wantedSuffix}";
                string color = (showWanted && rep.IsWanted) ? GeneralHelper.COLOR_ORANGE : GeneralHelper.COLOR_GREEN;
                AppraisalAndFakeDetector.Notify(msg, color);
                return msg;
            }
        }

        /// <summary>
        /// 若玩家开启“顾客进店自动识别改造人”，在新顾客到达柜台时自动扫描并提醒
        /// </summary>
        public static void TickAutoScan()
        {
            if (ModConfigStore.AutoScanAugOnArrival == null || !ModConfigStore.AutoScanAugOnArrival.Value)
                return;

            if (!PlayerStore.IsInstanceExist()) return;
            var ps = PlayerStore.Instance;
            var inst = ps.currentClientInstance;

            if (inst == null)
            {
                lastAutoScannedInstance = null;
                return;
            }

            if (inst == lastAutoScannedInstance) return;
            if (!ps.isClientArrived) return;

            // 新顾客已站稳柜台，执行自动识别
            bool playSound = ModConfigStore.AutoScanAugPlaySound == null || ModConfigStore.AutoScanAugPlaySound.Value;
            ScanCurrentClient(playSound);
        }
    }
}
