using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceQoLSuite
{
    /// <summary>
    /// 使用游戏原生 CustomUIManager / CustomUIBuilder 构建的多标签页总控面板：
    /// 完全融入原版 UI 风格，关闭时彻底销毁不吞鼠标点击，原生支持拖拽与 Esc 关闭。
    /// </summary>
    public static class ControlPanelUI
    {
        public const string WINDOW_ID = "deepspace_qol_control_panel";
        private static string lastStatus = "就绪 | F5改造人 | F6鉴定 | F7选货/拾荒 | F8面板 | F9整理 | F10联产 | F11拾荒";

        public static bool IsOpen =>
            CustomUIManager.Instance != null && CustomUIManager.Instance.IsOpen(WINDOW_ID);

        public static void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public static void Close()
        {
            if (CustomUIManager.Instance != null && CustomUIManager.Instance.IsOpen(WINDOW_ID))
            {
                CustomUIManager.Instance.CloseWindow(WINDOW_ID);
            }
        }

        public static void Open()
        {
            var mgr = CustomUIManager.Instance;
            if (mgr == null) return;

            if (mgr.IsOpen(WINDOW_ID))
            {
                mgr.CloseWindow(WINDOW_ID);
            }

            var b = CustomUIManager.Window(WINDOW_ID, "深空当铺全能助手 [本地纯净版]", CustomUIManager.LAYER_OVERLAY);
            b.UseMetaPrefabs(true)
             .SetSize(740f, 540f)
             .Center()
             .SetDraggable(true)
             .SetCloseOnEscape(true);

            b.AddLabel(lastStatus, "status_bar");
            b.AddSeparator("sep_top", 4);

            b.BeginTabs(6f);

            // ==================== 标签页 1：快捷总览 ====================
            b.BeginTab("快捷操作");
            b.AddHeader("常用一键功能", "hdr_quick");
            b.BeginRow(8f, TextAnchor.MiddleLeft);
            b.AddButton("一键识别改造人 (F5)", () =>
            {
                SetStatus(AugDetector.ScanCurrentClient(true));
                Open();
            }, "btn_quick_aug");
            b.AddButton("一键鉴定真假/估值 (F6)", () =>
            {
                SetStatus(AppraisalAndFakeDetector.RunOneClickInspect(false));
            }, "btn_quick_inspect");
            b.AddButton("一键按客户配货 (F7)", () =>
            {
                SetStatus(CustomerMatcher.AutoSelectBestForClient(false));
            }, "btn_quick_match");
            b.End();

            b.BeginRow(8f, TextAnchor.MiddleLeft);
            b.AddButton("全产业维护与收菜", () =>
            {
                SetStatus(IndustryAutomationEngine.RunFullCycleNow());
            }, "btn_quick_auto");
            b.AddButton("全产业智能联产 (F10)", () =>
            {
                var rep = SmartProductionEngine.RunAllSmartProduction(true);
                SetStatus("[智能联产] " + rep.FormatSummary());
            }, "btn_quick_smartprod");
            b.AddButton("一键智能整理 (F9)", () =>
            {
                SetStatus(SmartSortEngine.SmartSortContext());
            }, "btn_quick_sort");
            b.AddButton("拾荒拿最大价值 (F11)", () =>
            {
                SetStatus(ScavengeOptimizer.PackMaxValueLoot());
            }, "btn_quick_scav");
            b.End();

            b.AddSeparator("sep_items", 6);
            b.AddHeader("专属像素道具套件（免费领取 · 互相联动）", "hdr_items");
            b.BeginRow(6f, TextAnchor.MiddleLeft);
            b.AddButton("领取【虚空超容走私箱】", () =>
            {
                SetStatus(MegaSmugglerBay.GiveToPlayer());
            }, "btn_give_smuggler")
             .WithTooltip("2×2 专属像素图，多标签页防安检超大暗舱；自动与全产业中枢和联产芯片共享原料与违禁成品。");

            b.AddButton("领取【全产业中枢核心】", () =>
            {
                SetStatus(IndustryAutomationEngine.GiveHubToPlayer());
            }, "btn_give_hub")
             .WithTooltip("2×2 专属像素图，自动供电/浇水/净水/喂食/清粪/修笼/收菜；激活打开本面板。");

            b.AddButton("领取【智能联产芯片】", () =>
            {
                SetStatus(SmartProductionEngine.GiveModuleToPlayer());
            }, "btn_give_synth")
             .WithTooltip("1×1 迷你专属像素图，可放仓库或走私箱内：按手上资源自动合成顶级化学品/红酒/纯水/播种/熔炉供料。");
            b.End();

            b.AddSpace(6f);
            bool hasHub = IndustryAutomationEngine.HasAutomationHubOrBypass();
            int megaCount = MegaSmugglerBay.FindAllOwnedMegaBays().Count;
            var augOverview = AugDetector.InspectCurrentClient();
            string augStateText = !augOverview.HasClient
                ? "无顾客"
                : (augOverview.IsAug ? $"[改造人 T{augOverview.AugTier} · {AugDetector.FormatIdleTell(augOverview.IdleTell)}]" : "[正常人类]");
            b.AddLabel($"自动化：{(hasHub ? "[已激活]" : "[未持有核心]")}  |  超大走私箱：{megaCount} 个  |  当前顾客：{augStateText} (站内渗透:{augOverview.AugPresence}%)", "lbl_overview_state");

            // ==================== 标签页 2：鉴定真假与改造人 ====================
            b.BeginTab("鉴定/改造人");
            b.BeginScroll(380f);
            b.AddHeader("一键鉴定真假 & 精准估值", "hdr_appraise");
            b.AddLabel("支持：鉴定品精确基准值（兼容其他Mod）、香烟/粮票/注射器真伪揭穿、虚标水纯度/重量/耐久/金属纯度/化学成分/假酒/弹药箱。", "lbl_appraise_desc");

            b.BeginRow(8f, TextAnchor.MiddleLeft);
            b.AddButton("一键鉴定柜台 / 当前检查品 (F6)", () =>
            {
                SetStatus(AppraisalAndFakeDetector.RunOneClickInspect(false));
            }, "btn_appraise_run");
            b.AddButton("鉴定界面直接提交精准估值", () =>
            {
                SetStatus(AppraisalAndFakeDetector.RunOneClickInspect(true));
            }, "btn_appraise_submit");
            b.End();

            b.AddSeparator("sep_appraise_cfg", 6);
            b.AddToggle("Tooltip 悬浮显示鉴定品真实估值", ModConfigStore.ShowAppraisalTooltip.Value, v =>
            {
                ModConfigStore.ShowAppraisalTooltip.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_tip_app");

            b.AddToggle("Tooltip 悬浮显示真假/虚标/水纯度信息", ModConfigStore.ShowFakeTooltip.Value, v =>
            {
                ModConfigStore.ShowFakeTooltip.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_tip_fake");

            b.AddToggle("在鉴定窗口按 F6 时自动直接提交估价", ModConfigStore.AutoSubmitAppraisal.Value, v =>
            {
                ModConfigStore.AutoSubmitAppraisal.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_auto_sub");

            b.AddSeparator("sep_aug_sec", 6);
            b.AddHeader("一键识别改造人 (Aug) & 通缉检测", "hdr_aug");
            var augRep = AugDetector.InspectCurrentClient();
            string augLine = !augRep.HasClient
                ? $"当前柜台无顾客 | 站内改造人渗透度：{augRep.AugPresence}%"
                : (augRep.IsAug
                    ? $"[警报：改造人!] {augRep.ClientName} | 等级:T{augRep.AugTier} | 破绽:{AugDetector.FormatIdleTell(augRep.IdleTell)} | 渗透度:{augRep.AugPresence}%"
                    : $"[安全：正常人类] {augRep.ClientName} | 站内渗透度:{augRep.AugPresence}%");
            b.AddLabel(augLine, "lbl_aug_status");

            b.BeginRow(8f, TextAnchor.MiddleLeft);
            b.AddButton("一键扫描当前顾客改造人 (F5)", () =>
            {
                SetStatus(AugDetector.ScanCurrentClient(true));
                Open();
            }, "btn_aug_scan");
            b.End();

            b.AddToggle("顾客进店自动识别改造人（无需手动按 F5）", ModConfigStore.AutoScanAugOnArrival.Value, v =>
            {
                ModConfigStore.AutoScanAugOnArrival.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_aug_auto");

            b.AddToggle("识别时播放扫描 / 警报音效", ModConfigStore.AutoScanAugPlaySound.Value, v =>
            {
                ModConfigStore.AutoScanAugPlaySound.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_aug_snd");

            b.AddToggle("扫描时顺带提示通缉犯（含隐蔽通缉）", ModConfigStore.AugDetectShowWanted.Value, v =>
            {
                ModConfigStore.AugDetectShowWanted.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_aug_wanted");
            b.End();

            // ==================== 标签页 3：按客户需求选货 ====================
            b.BeginTab("客户选货");
            var clientInfo = CustomerMatcher.GetCurrentClientSummary();
            if (!clientInfo.HasClient)
            {
                b.AddHeader("当前暂无到店客户", "hdr_no_client");
                b.AddLabel("等客户上门后按 F7 或点击下方刷新，即可实时分析客户需求并挑选商品。", "lbl_no_client");
                b.AddButton("刷新客户状态", () => Open(), "btn_refresh_client_none");
            }
            else
            {
                string budgetStr = clientInfo.UseBudget ? $"{clientInfo.RemainingBudget} Cr" : "无上限/特殊";
                b.AddHeader($"当前客户：{clientInfo.Name} ({clientInfo.IntentLabel})", "hdr_client");
                b.AddLabel($"剩余预算：{budgetStr}  |  要求多样：{(clientInfo.RequireVariety ? "是" : "否")}  |  拒收违禁：{(clientInfo.NoContraband ? "是" : "否")}", "lbl_client_info");

                b.BeginRow(6f, TextAnchor.MiddleLeft);
                b.AddButton("一键配满预算 (F7)", () =>
                {
                    SetStatus(CustomerMatcher.AutoSelectBestForClient(false));
                    Open();
                }, "btn_match_fill");
                b.AddButton("仅选最佳1件", () =>
                {
                    SetStatus(CustomerMatcher.AutoSelectBestForClient(true));
                    Open();
                }, "btn_match_one");
                b.AddButton("收回后柜台商品", () =>
                {
                    SetStatus(CustomerMatcher.RecallOwnedFromBackCounter());
                    Open();
                }, "btn_recall_back");
                b.AddButton("刷新列表", () => Open(), "btn_refresh_client");
                b.End();

                b.BeginRow(10f, TextAnchor.MiddleLeft);
                b.AddToggle("含走私箱", ModConfigStore.MatcherIncludeSmugglerBay.Value, v =>
                {
                    ModConfigStore.MatcherIncludeSmugglerBay.Set(v);
                    ModConfigStore.Config.Save();
                    Open();
                }, "tgl_m_smug");
                b.AddToggle("含展示柜", ModConfigStore.MatcherIncludeDisplayCase.Value, v =>
                {
                    ModConfigStore.MatcherIncludeDisplayCase.Set(v);
                    ModConfigStore.Config.Save();
                    Open();
                }, "tgl_m_show");
                b.AddToggle("严格控预算", ModConfigStore.MatcherRespectBudget.Value, v =>
                {
                    ModConfigStore.MatcherRespectBudget.Set(v);
                    ModConfigStore.Config.Save();
                }, "tgl_m_bud");
                b.End();

                var matches = CustomerMatcher.FindMatchingItems();
                b.AddLabel($"共匹配到 {matches.Count} 件可售商品（点击任意一项立即送到后柜台）：", "lbl_match_cnt");

                b.BeginScroll(210f);
                int maxShow = Math.Min(matches.Count, 40);
                for (int i = 0; i < maxShow; i++)
                {
                    var m = matches[i];
                    var captured = m;
                    string tag = captured.IsGunOrderMatch
                        ? $"[枪单 奖励{captured.EstimatedOffer}Cr 加分项×{captured.GunBonusCount}]"
                        : (captured.FitsBudget ? $"[约 {captured.EstimatedOffer} Cr]" : $"[超预算 {captured.EstimatedOffer} Cr]");
                    string btnText = $"{captured.DisplayName}  |  {captured.SourceLocation}  |  {tag}";
                    b.AddButton(btnText, () =>
                    {
                        bool ok = CustomerMatcher.MoveToSellCounter(captured.Item);
                        SetStatus(ok ? $"已将【{captured.DisplayName}】放到后柜台" : "后柜台空间不足，移动失败");
                        Open();
                    }, $"btn_cand_{i}");
                }
                if (matches.Count == 0)
                {
                    b.AddLabel("（当前仓库/走私箱内暂无匹配商品）", "lbl_match_empty");
                }
                b.End();
            }

            // ==================== 标签页 4：全产业自动化 ====================
            b.BeginTab("产业自动化");
            b.AddHeader("全产业夜间自动化配置", "hdr_auto");

            b.BeginRow(8f, TextAnchor.MiddleLeft);
            b.AddButton("立即执行一轮全产业维护与收菜", () =>
            {
                SetStatus(IndustryAutomationEngine.RunFullCycleNow());
            }, "btn_auto_now");
            b.AddButton("领取【自动化总控核心】", () =>
            {
                SetStatus(IndustryAutomationEngine.GiveHubToPlayer());
            }, "btn_auto_give");
            b.End();

            b.BeginScroll(280f);
            b.AddToggle("需要持有【自动化总控核心】道具才自动运行", ModConfigStore.AutoRequireHubItem.Value, v =>
            {
                ModConfigStore.AutoRequireHubItem.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_auto_req");

            b.AddToggle("⚡ 自动满充全店机器电池槽与可充电池", ModConfigStore.AutoRechargePower.Value, v =>
            {
                ModConfigStore.AutoRechargePower.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_auto_pwr");

            b.AddToggle("🌱 水培种植自动化（自动补纯水 + 晨间收菜）", ModConfigStore.AutoHydroponics.Value, v =>
            {
                ModConfigStore.AutoHydroponics.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_auto_hydro");

            b.AddToggle("🐟 水产养殖自动化（RAS 净水/补水 + 屠宰收获）", ModConfigStore.AutoAquaculture.Value, v =>
            {
                ModConfigStore.AutoAquaculture.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_auto_aqua");

            b.AddToggle("🐀 畜牧养鼠自动化（清粪 + 修笼 + 屠宰收获 + 鼠夹收鼠）", ModConfigStore.AutoHusbandry.Value, v =>
            {
                ModConfigStore.AutoHusbandry.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_auto_husb");

            b.AddToggle("🥣 喂食机自动粉碎投入食物 + 防饿死基础补料", ModConfigStore.AutoRefillDispenserKcal.Value, v =>
            {
                ModConfigStore.AutoRefillDispenserKcal.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_auto_disp");

            b.AddToggle("🏭 通用机器自动收产出（熔炉/打印机/培养肉/化学/瓶子/箱子及Mod机器）", ModConfigStore.AutoCollectOutputs.Value, v =>
            {
                ModConfigStore.AutoCollectOutputs.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_auto_out");

            b.AddToggle("🍷 自动收取达标陈酿美酒（评分 ≥ 设定值）", ModConfigStore.AutoCollectAgedWine.Value, v =>
            {
                ModConfigStore.AutoCollectAgedWine.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_auto_wine");

            b.AddToggle("🧹 自动清理店面垃圾（保持最高店面整洁度）", ModConfigStore.AutoCleanGarbage.Value, v =>
            {
                ModConfigStore.AutoCleanGarbage.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_auto_garb");

            b.AddToggle("📦 自动化产出优先收纳进【超大走私箱】（满则入主仓）", ModConfigStore.AutoCollectToSmugglerBayFirst.Value, v =>
            {
                ModConfigStore.AutoCollectToSmugglerBayFirst.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_auto_smugfirst");
            b.End();

            // ==================== 标签页 5：智能资源最佳联产 ====================
            b.BeginTab("智能联产");
            var snap = SmartProductionEngine.AnalyzeAvailableResources();
            b.AddHeader("按手上现有资源自动做出最好成品（闭环联动）", "hdr_sp");

            b.BeginRow(6f, TextAnchor.MiddleLeft);
            b.AddButton("一键全链联产 (F10)", () =>
            {
                var rep = SmartProductionEngine.RunAllSmartProduction(true);
                SetStatus("[智能联产] " + rep.FormatSummary());
                Open();
            }, "btn_sp_all");
            b.AddButton("仅合成最佳化学品", () =>
            {
                var dict = new Dictionary<string, int>();
                int cnt = SmartProductionEngine.RunAutoChemistryProduction(dict);
                string txt = cnt > 0
                    ? "已合成实验室级化学品: " + string.Join("、", System.Linq.Enumerable.Select(dict, kv => $"{kv.Key}×{kv.Value}"))
                    : "当前化学原料不足或目标仓库/走私箱已满";
                AppraisalAndFakeDetector.Notify(txt, cnt > 0 ? GeneralHelper.COLOR_GREEN : GeneralHelper.COLOR_ORANGE);
                SetStatus(txt);
                Open();
            }, "btn_sp_chem");
            b.AddButton("刷新资源盘点", () => Open(), "btn_sp_refresh");
            b.End();

            b.BeginRow(6f, TextAnchor.MiddleLeft);
            b.AddButton("一键顶级酿酒", () =>
            {
                int n = SmartProductionEngine.RunAutoWineProduction();
                string txt = n > 0 ? $"已启动 {n} 瓶顶级红酒发酵并入架" : "缺少空酒瓶或浆果原料";
                AppraisalAndFakeDetector.Notify(txt, n > 0 ? GeneralHelper.COLOR_GREEN : GeneralHelper.COLOR_ORANGE);
                SetStatus(txt);
                Open();
            }, "btn_sp_wine");
            b.AddButton("一键净水提纯", () =>
            {
                int n = SmartProductionEngine.RunAutoWaterPurification();
                string txt = n > 0 ? $"已将 {n} 瓶普通水提纯至 99.9%+ 纯净水" : "当前没有待提纯的普通水瓶";
                AppraisalAndFakeDetector.Notify(txt, n > 0 ? GeneralHelper.COLOR_GREEN : GeneralHelper.COLOR_ORANGE);
                SetStatus(txt);
                Open();
            }, "btn_sp_water");
            b.AddButton("水培优选播种", () =>
            {
                int n = SmartProductionEngine.RunAutoHydroponicsSeeding();
                string txt = n > 0 ? $"已为 {n} 台空闲水培机播下最高价值种子" : "没有空闲水培机或可用种子";
                AppraisalAndFakeDetector.Notify(txt, n > 0 ? GeneralHelper.COLOR_GREEN : GeneralHelper.COLOR_ORANGE);
                SetStatus(txt);
                Open();
            }, "btn_sp_hydro");
            b.AddButton("熔炉自动投料", () =>
            {
                int n = SmartProductionEngine.RunAutoFurnaceFeeding();
                string txt = n > 0 ? $"已向空闲熔炉投入 {n} 份废金属原料" : "没有空闲熔炉或多余废金属";
                AppraisalAndFakeDetector.Notify(txt, n > 0 ? GeneralHelper.COLOR_GREEN : GeneralHelper.COLOR_ORANGE);
                SetStatus(txt);
                Open();
            }, "btn_sp_furnace");
            b.End();

            b.BeginScroll(245f);
            b.AddLabel(
                $"化学资源(uL)：诺莫 {snap.GetChem(Liquid.LIQUID_NOMORE)} | 梦菇浆/萃 {snap.GetChem(Liquid.LIQUID_DREAM_CAP_MUSH)}/{snap.GetChem(Liquid.LIQUID_DREAM_CAP_EXTRACT)} | 噩梦浆/萃 {snap.GetChem(Liquid.LIQUID_NIGHTMARE_CAP_MUSH)}/{snap.GetChem(Liquid.LIQUID_NIGHTMARE_EXTRACT)}",
                "lbl_sp_chem1");
            b.AddLabel(
                $"试剂/辅助(uL)：酒精 {snap.GetChem(Liquid.LIQUID_ALCOHOL)} | 还原剂 {snap.GetChem(Liquid.LIQUID_REDUCING_AGENT)} | 脂键剂 {snap.GetChem(Liquid.LIQUID_LIPOBOND_AGENT)} | 甲醇/芬达 {snap.GetChem(Liquid.LIQUID_METHYLOL)}/{snap.GetChem(Liquid.LIQUID_FANTA)}",
                "lbl_sp_chem2");
            b.AddLabel(
                $"其他产业：空酒瓶 {snap.EmptyWineBottles} / 浆果 {snap.BestBerryCount} / 酵母 {snap.YeastCount} | 待提纯水 {snap.PurifiableWaterContainers} | 空闲水培 {snap.IdleHydroponics} / 种子 {snap.SeedCount} | 空闲熔炉 {snap.IdleFurnaces} / 废料 {snap.ScrapCount}",
                "lbl_sp_other");

            b.AddSeparator("sep_sp_cfg", 4);
            b.AddToggle("每天早晨自动收菜后联动执行智能联产", ModConfigStore.SmartProdAutoDaily.Value, v =>
            {
                ModConfigStore.SmartProdAutoDaily.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_sp_daily");

            b.AddToggle("🧪 自动合成最高纯度化学品（诺莫>噩梦粉>芬达>迷梦粉>氰化>咖啡因>避孕药）", ModConfigStore.SmartProdChemistry.Value, v =>
            {
                ModConfigStore.SmartProdChemistry.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_sp_chem");

            b.AddToggle("🍷 自动优选最高成色浆果 + 最强酵母酿酒并入架", ModConfigStore.SmartProdWine.Value, v =>
            {
                ModConfigStore.SmartProdWine.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_sp_wine");

            b.AddToggle("💧 自动提纯普通水瓶至 99.9%+ 纯净水", ModConfigStore.SmartProdWaterPurify.Value, v =>
            {
                ModConfigStore.SmartProdWaterPurify.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_sp_water");

            b.AddToggle("🌱 自动给空闲水培机播种最高价值种子（反哺化学/酿酒）", ModConfigStore.SmartProdHydroSeed.Value, v =>
            {
                ModConfigStore.SmartProdHydroSeed.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_sp_hydro");

            b.AddToggle("🔥 自动将多余废金属投入空闲熔炉", ModConfigStore.SmartProdFurnace.Value, v =>
            {
                ModConfigStore.SmartProdFurnace.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_sp_furn");
            b.End();

            // ==================== 标签页 6：走私箱、整理与拾荒 ====================
            b.BeginTab("整理/拾荒/走私");
            b.BeginScroll(380f);
            b.AddHeader("拾荒最大价值一键打包（2D 网格+口袋价值最大化）", "hdr_scav");
            b.AddButton("一键挑选当前背包能带走的最大价值物品 (外出按 F7 或 F11)", () =>
            {
                SetStatus(ScavengeOptimizer.PackMaxValueLoot());
            }, "btn_scav_pack");

            b.BeginRow(10f, TextAnchor.MiddleLeft);
            b.AddToggle("允许置换包内低价货", ModConfigStore.ScavAllowSwapWithBackpack.Value, v =>
            {
                ModConfigStore.ScavAllowSwapWithBackpack.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_scav_swap");
            b.AddToggle("联动左右口袋", ModConfigStore.ScavUsePockets.Value, v =>
            {
                ModConfigStore.ScavUsePockets.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_scav_pock");
            b.AddToggle("保护随身工具/扫描仪", ModConfigStore.ScavProtectCarriedTools.Value, v =>
            {
                ModConfigStore.ScavProtectCarriedTools.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_scav_prot");
            b.End();

            b.AddSeparator("sep_scav_sort", 6);
            b.AddHeader("增强一键整理（自动保护模块舱/动物笼/水产箱）", "hdr_sort");

            b.BeginRow(8f, TextAnchor.MiddleLeft);
            b.AddButton("整理当前打开的窗口 / 主仓 (F9)", () =>
            {
                SetStatus(SmartSortEngine.SmartSortContext());
            }, "btn_sort_ctx");
            b.AddButton("整理主仓库与后柜台", () =>
            {
                SetStatus(SmartSortEngine.SortMainAndBackCounter());
            }, "btn_sort_main");
            b.End();

            b.BeginRow(8f, TextAnchor.MiddleLeft);
            b.AddButton("整理全部超大走私箱分页", () =>
            {
                SetStatus(SmartSortEngine.SortAllMegaSmugglerBays());
            }, "btn_sort_mega");
            b.AddButton("全店大整理（所有仓库/储物箱/走私箱）", () =>
            {
                SetStatus(SmartSortEngine.SortEntireStore());
            }, "btn_sort_all");
            b.End();

            b.AddSeparator("sep_sort_cfg", 6);
            b.AddToggle("整理前先安全合并同类可堆叠物品", ModConfigStore.SortMergeStacksFirst.Value, v =>
            {
                ModConfigStore.SortMergeStacksFirst.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_sort_merge");

            b.AddToggle("优先摆放大型物品（空间利用率最高）", ModConfigStore.SortBigItemsFirst.Value, v =>
            {
                ModConfigStore.SortBigItemsFirst.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_sort_big");

            b.AddToggle("从容器底部/末尾开始紧凑排列", ModConfigStore.SortFromEnd.Value, v =>
            {
                ModConfigStore.SortFromEnd.Set(v);
                ModConfigStore.Config.Save();
            }, "tgl_sort_end");

            b.AddSeparator("sep_smug_sec", 6);
            b.AddHeader("超大容量多页防安检走私箱", "hdr_smug");
            b.AddLabel($"当前配置：{ModConfigStore.MegaSmugglerTabCount.Value} 页 × ({ModConfigStore.MegaSmugglerWidth.Value}×{ModConfigStore.MegaSmugglerHeight.Value}) = {ModConfigStore.MegaSmugglerTabCount.Value * ModConfigStore.MegaSmugglerWidth.Value * ModConfigStore.MegaSmugglerHeight.Value} 格（可在标题栏 Mod 设置中自定义）", "lbl_smug_cfg");
            b.AddButton("免费领取一个【虚空超容走私箱】", () =>
            {
                SetStatus(MegaSmugglerBay.GiveToPlayer());
            }, "btn_smug_give2");
            b.End();

            b.EndTabs();
            b.Show();
        }

        private static void SetStatus(string text)
        {
            lastStatus = text ?? "";
            var mgr = CustomUIManager.Instance;
            if (mgr != null && mgr.IsOpen(WINDOW_ID))
            {
                var el = mgr.GetElement(WINDOW_ID, "status_bar");
                el?.SetText(lastStatus);
            }
        }
    }
}
