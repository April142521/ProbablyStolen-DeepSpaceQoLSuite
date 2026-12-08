using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceQoLSuite
{
    public static class AppraisalAndFakeDetector
    {
        public struct InspectionReport
        {
            public bool IsAppraisalItem;
            public int AppraisalTrueValue;
            public bool IsVisualInspectable;
            public bool IsCounterfeit;
            public string VisualType;
            public List<string> VisualIssueTags;
            public List<string> VisualIssueLabels;
            public List<string> ExposableFeatureSummary;
            public bool IsAmmoBoxInaccurate;
            public bool IsCounterfeitWine;
            public bool IsContraband;
            public int ContrabandLevel;
            public bool HasAnyIssue =>
                IsCounterfeit ||
                (ExposableFeatureSummary != null && ExposableFeatureSummary.Count > 0) ||
                IsAmmoBoxInaccurate ||
                IsCounterfeitWine;
        }

        public static InspectionReport Analyze(GameItem item)
        {
            var r = new InspectionReport
            {
                VisualIssueTags = new List<string>(),
                VisualIssueLabels = new List<string>(),
                ExposableFeatureSummary = new List<string>()
            };

            if (item == null) return r;

            // 1. 鉴定品真实价值 (兼容原版 + 所有通过 ModHelper.AddAppraisalItem 注册的 Mod 鉴定品)
            if (item.IsTag(AppraisalHelper.APPRAISAL_ITEM))
            {
                r.IsAppraisalItem = true;
                try
                {
                    r.AppraisalTrueValue = AppraisalHelper.GetCorrectBaseValue(item);
                }
                catch
                {
                    r.AppraisalTrueValue = 0;
                }
            }

            // 2. 香烟真伪检测
            if (item.IsTag(InsCigaretteHelper.CIGARETTE_TAG))
            {
                r.IsVisualInspectable = true;
                r.VisualType = "香烟";
                CheckTag(item, InsCigaretteHelper.CIGARETTE_LETTERING_ISSUE, "字样印刷异常", r);
                CheckTag(item, InsCigaretteHelper.CIGARETTE_COLOR_ISSUE, "颜色/色差异常", r);
                CheckTag(item, InsCigaretteHelper.CIGARETTE_SEAL_ISSUE, "封条异常", r);
                CheckTag(item, InsCigaretteHelper.CIGARETTE_LOGO_ISSUE, "标志/Logo异常", r);
                CheckTag(item, InsCigaretteHelper.CIGARETTE_BOX_ISSUE, "包装盒异常", r);
            }

            // 3. 粮票/邮票真伪检测
            if (item.IsTag(InsStampHelper.FOOD_STAMP_TAG))
            {
                r.IsVisualInspectable = true;
                r.VisualType = "票据/粮票";
                CheckTag(item, InsStampHelper.STAMP_SEAL_ISSUE, "印章/封签异常", r);
                CheckTag(item, InsStampHelper.STAMP_LOGO_ISSUE, "标志异常", r);
                CheckTag(item, InsStampHelper.STAMP_CHIP_ISSUE, "芯片异常", r);
                CheckTag(item, InsStampHelper.STAMP_LETTERING_ISSUE, "字样异常", r);
                CheckTag(item, InsStampHelper.STAMP_AMOUNT_ISSUE, "面额异常", r);
            }

            // 4. 注射器真伪/过期/报废检测
            if (item.IsTag(InsInjectorHelper.INS_INJECTOR_TAG))
            {
                r.IsVisualInspectable = true;
                r.VisualType = "注射器";
                CheckTag(item, InsInjectorHelper.ISSUE_INDICATOR, "指示剂异常", r);
                CheckTag(item, InsInjectorHelper.ISSUE_LABEL, "标签/厂商异常", r);
                CheckTag(item, InsInjectorHelper.ISSUE_COLOR, "液色异常", r);
                CheckTag(item, InsInjectorHelper.ISSUE_SERIAL, "召回批次序列号", r);
                CheckTag(item, InsInjectorHelper.ISSUE_BODY, "针体破损/异常", r);
            }

            // 5. 隐藏虚标特征（假重量、假纯度水、假金属纯度、假耐久、假化学成分、隐藏瑕疵等）
            if (item.itemFeatures != null)
            {
                foreach (var feat in item.itemFeatures)
                {
                    if (feat == null || feat.isDisabled) continue;
                    bool canExpose = false;
                    try { canExpose = feat.CanExposeFeature(); } catch { }
                    if (canExpose && !feat.IsExposed())
                    {
                        string fakeDisp = SafeStr(() => feat.GetBaseFakeDisplay());
                        string realDisp = SafeStr(() => feat.GetBaseRealDisplay());
                        if (string.IsNullOrEmpty(realDisp))
                            realDisp = SafeStr(() => feat.GetActualDisplay());
                        string detail = !string.IsNullOrEmpty(fakeDisp) && !string.IsNullOrEmpty(realDisp) && fakeDisp != realDisp
                            ? $"{fakeDisp} → 实为 {realDisp}"
                            : (!string.IsNullOrEmpty(realDisp) ? realDisp : "隐藏造假特征");
                        r.ExposableFeatureSummary.Add(detail);
                    }
                }
            }

            // 6. 弹药箱缺斤短两/内容不符检测
            try
            {
                if (AmmoBoxHelper.IsAmmoBox(item) && !AmmoBoxHelper.IsPackageAccurate(item))
                {
                    r.IsAmmoBoxInaccurate = true;
                }
            }
            catch { }

            // 7. 假酒检测
            if (item.IsTag(WineHelper.WINE_COUNTERFEIT_TAG))
            {
                r.IsCounterfeitWine = true;
            }

            // 8. 违禁品信息
            try
            {
                if (ContrabandHelper.IsContraband(item))
                {
                    r.IsContraband = true;
                    r.ContrabandLevel = ContrabandHelper.GetContrabandLevelInInt(item);
                }
            }
            catch { }

            return r;
        }

        private static void CheckTag(GameItem item, string tag, string label, InspectionReport report)
        {
            if (item.IsTag(tag))
            {
                report.IsCounterfeit = true;
                report.VisualIssueTags.Add(tag);
                report.VisualIssueLabels.Add(label);
            }
        }

        private static string SafeStr(Func<string> getter)
        {
            try { return getter() ?? ""; } catch { return ""; }
        }

        /// <summary>
        /// 官方 ModHook.OnCreateTooltipLate 回调：在物品 Tooltip 上清晰标注真假与精准价值
        /// </summary>
        public static void OnCreateTooltipLate(RichTextBuilder builder, GameItem item)
        {
            if (builder == null || item == null) return;
            bool showAppraisal = ModConfigStore.ShowAppraisalTooltip != null && ModConfigStore.ShowAppraisalTooltip.Value;
            bool showFake = ModConfigStore.ShowFakeTooltip != null && ModConfigStore.ShowFakeTooltip.Value;
            if (!showAppraisal && !showFake) return;

            var report = Analyze(item);

            if (showAppraisal && report.IsAppraisalItem)
            {
                string valStr = report.AppraisalTrueValue > 0
                    ? $"[助手鉴定] 真实估值: {report.AppraisalTrueValue} Cr"
                    : "[助手鉴定] 鉴定品 (未能解析基准值)";
                builder.AddLine(valStr, true, RenderHandler.ColorPalette.LightCyan, true, false, false, false,
                    RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);
            }

            if (showFake)
            {
                if (report.IsVisualInspectable)
                {
                    if (report.IsCounterfeit)
                    {
                        string issues = string.Join(" / ", report.VisualIssueLabels);
                        builder.AddLine($"[助手验真] 假货/问题品 ({report.VisualType}): {issues}", true,
                            RenderHandler.ColorPalette.LightRed, true, false, false, false,
                            RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);
                    }
                    else
                    {
                        builder.AddLine($"[助手验真] 正品 ({report.VisualType})", true,
                            RenderHandler.ColorPalette.LightGreen, true, false, false, false,
                            RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);
                    }
                }

                if (report.ExposableFeatureSummary.Count > 0)
                {
                    foreach (var line in report.ExposableFeatureSummary)
                    {
                        builder.AddLine($"[助手验真] 虚标可揭穿: {line}", true,
                            RenderHandler.ColorPalette.LightOrange, true, false, false, false,
                            RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);
                    }
                }

                if (report.IsAmmoBoxInaccurate)
                {
                    builder.AddLine("[助手验真] 弹药箱封包虚标/数量或口径不符!", true,
                        RenderHandler.ColorPalette.LightRed, true, false, false, false,
                        RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);
                }

                if (report.IsCounterfeitWine)
                {
                    builder.AddLine("[助手验真] 假酒 (勾兑仿冒品)", true,
                        RenderHandler.ColorPalette.LightRed, true, false, false, false,
                        RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);
                }

                // 液体容器真实纯度显示（即使尚未试纸/扫描）
                if (item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG) && !WaterHelper.IsEmpty(item))
                {
                    try
                    {
                        int purity = WaterHelper.GetWaterPurity(item);
                        int volMl = WaterHelper.GetCurrentCapacityML(item);
                        string pct = WaterFeatureHelper.FormatPurityPercentage(purity);
                        string gradeName = WaterFeatureHelper.GetWaterDisplayName(purity);
                        builder.AddLine($"[助手水检] 真实纯度: {pct} ({gradeName}) | {volMl}mL", true,
                            RenderHandler.ColorPalette.LightCyan, false, false, false, false,
                            RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None, RenderHandler.ColorPalette.None);
                    }
                    catch { }
                }
            }
        }

        /// <summary>
        /// 一键鉴定入口（F6 或界面按钮）：
        /// 1) 若正在放大镜/鉴定界面：自动填写真实估值（或直接提交） / 自动勾选并揭穿视觉假货
        /// 2) 若在主店面：自动扫描前后柜台与当前谈判品，揭穿全部虚标特征、报告鉴定真值与视觉假货
        /// </summary>
        public static string RunOneClickInspect(bool forceSubmitAppraisal = false)
        {
            // 优先处理当前打开的放大镜/鉴定界面
            var ins = InspectionUIManager.Instance;
            if (ins != null && ins.panel != null && ins.panel.activeInHierarchy && ins.currentInspectingItem != null)
            {
                return HandleOpenInspectionUI(ins, forceSubmitAppraisal);
            }

            // 否则扫描当前柜台/天平/谈判物品
            var targets = CollectCounterInspectionTargets();
            if (targets.Count == 0)
            {
                Notify("柜台上暂无待鉴定的商品", GeneralHelper.COLOR_ORANGE);
                return "柜台上暂无待鉴定的商品。";
            }

            int exposedCount = 0;
            int genuineCount = 0;
            int fakeCount = 0;
            var messages = new List<string>();
            GameItem firstVisualFake = null;
            InspectionReport firstVisualFakeReport = default;

            foreach (var item in targets)
            {
                var rep = Analyze(item);
                string itemName = item.GetDisplayName(true);

                // 1) 鉴定品价值
                if (rep.IsAppraisalItem)
                {
                    messages.Add($"[鉴定真值] {itemName}: {rep.AppraisalTrueValue} Cr");
                }

                // 2) 揭穿全部可揭穿虚标特征（假水/假重/假纯度/假耐久/隐藏瑕疵等）
                if (item.itemFeatures != null)
                {
                    foreach (var feat in item.itemFeatures)
                    {
                        if (feat == null || feat.isDisabled) continue;
                        try
                        {
                            if (!feat.IsFeatureDiscovered())
                                feat.DiscoverFeature();
                            if (feat.CanExposeFeature() && !feat.IsExposed())
                            {
                                feat.ExposeFeature(false, false);
                                exposedCount++;
                            }
                        }
                        catch { }
                    }
                }

                // 3) 视觉真假判断
                if (rep.IsVisualInspectable)
                {
                    if (rep.IsCounterfeit)
                    {
                        fakeCount++;
                        messages.Add($"[假货] {itemName}: {string.Join("/", rep.VisualIssueLabels)}");
                        if (firstVisualFake == null && !item.IsTag(InspectableHelper.ALREADY_CONFRONTED_TAG))
                        {
                            firstVisualFake = item;
                            firstVisualFakeReport = rep;
                        }
                    }
                    else
                    {
                        genuineCount++;
                        messages.Add($"[正品] {itemName}");
                    }
                }

                if (rep.IsAmmoBoxInaccurate)
                {
                    fakeCount++;
                    messages.Add($"[弹药箱虚标] {itemName}");
                }

                if (rep.IsCounterfeitWine)
                {
                    fakeCount++;
                    messages.Add($"[假酒] {itemName}");
                }
            }

            // 如果有未质问的视觉假货且当前在交易中，直接发起准确质问
            if (firstVisualFake != null && !InspectionUIManager.IsConfrontLocked())
            {
                TryTriggerVisualConfront(firstVisualFake, firstVisualFakeReport);
            }

            // 刷新谈判价格界面
            try
            {
                if (NegociationUIManager.Instance != null)
                    NegociationUIManager.Instance.RefreshUI();
            }
            catch { }

            string summary;
            if (messages.Count == 0 && exposedCount == 0)
            {
                summary = $"已扫描 {targets.Count} 件柜台物品，未发现假货或虚标。";
                Notify(summary, GeneralHelper.COLOR_GREEN);
            }
            else
            {
                if (exposedCount > 0)
                    messages.Insert(0, $"已揭穿 {exposedCount} 项虚标/隐藏特征");
                summary = string.Join(" | ", messages);
                Notify(summary, fakeCount > 0 || exposedCount > 0 ? GeneralHelper.COLOR_ORANGE : GeneralHelper.COLOR_GREEN);
            }

            return summary;
        }

        private static string HandleOpenInspectionUI(InspectionUIManager ins, bool forceSubmitAppraisal)
        {
            var item = ins.currentInspectingItem;
            var rep = Analyze(item);
            string itemName = item.GetDisplayName(true);

            // A. 鉴定品估价界面
            if (rep.IsAppraisalItem)
            {
                int trueVal = rep.AppraisalTrueValue;
                if (trueVal <= 0)
                {
                    Notify($"无法计算 {itemName} 的鉴定真值", GeneralHelper.COLOR_RED);
                    return $"无法计算 {itemName} 的鉴定真值。";
                }

                if (ins.apprisalServiceInputField != null)
                {
                    ins.apprisalServiceInputField.text = trueVal.ToString();
                }

                bool shouldSubmit = forceSubmitAppraisal || (ModConfigStore.AutoSubmitAppraisal != null && ModConfigStore.AutoSubmitAppraisal.Value);
                if (shouldSubmit)
                {
                    try
                    {
                        AppraisalServiceHelper.OnEstimate(item, trueVal);
                        ins.CloseUI();
                        string msg = $"已提交精确估值: {trueVal} Cr ({itemName})";
                        Notify(msg, GeneralHelper.COLOR_GREEN);
                        return msg;
                    }
                    catch (Exception ex)
                    {
                        string msg = $"自动提交估价失败，已填入 {trueVal} Cr: {ex.Message}";
                        Notify(msg, GeneralHelper.COLOR_ORANGE);
                        return msg;
                    }
                }
                else
                {
                    string msg = $"已自动填入准确估值: {trueVal} Cr ({itemName})，点击提交即可获得满分评价";
                    Notify(msg, GeneralHelper.COLOR_GREEN);
                    return msg;
                }
            }

            // B. 视觉检查（香烟/粮票/注射器）
            if (rep.IsVisualInspectable)
            {
                if (!rep.IsCounterfeit)
                {
                    string msg = $"✅ {itemName} 鉴定结果：正品（无任何瑕疵）";
                    Notify(msg, GeneralHelper.COLOR_GREEN);
                    return msg;
                }

                string issues = string.Join(" / ", rep.VisualIssueLabels);
                if (!InspectionUIManager.IsConfrontLocked() && !item.IsTag(InspectableHelper.ALREADY_CONFRONTED_TAG))
                {
                    if (TryTriggerVisualConfront(item, rep))
                    {
                        ins.CloseUI();
                        string msg = $"❌ 已一键揭穿假货 {itemName} ({issues})";
                        Notify(msg, GeneralHelper.COLOR_GREEN);
                        return msg;
                    }
                }

                string info = $"❌ 检测到假货 {itemName}：{issues}";
                Notify(info, GeneralHelper.COLOR_RED);
                return info;
            }

            // C. 其他物品特征揭穿
            int exposed = 0;
            if (item.itemFeatures != null)
            {
                foreach (var feat in item.itemFeatures)
                {
                    if (feat == null || feat.isDisabled) continue;
                    try
                    {
                        if (!feat.IsFeatureDiscovered()) feat.DiscoverFeature();
                        if (feat.CanExposeFeature() && !feat.IsExposed())
                        {
                            feat.ExposeFeature(false, false);
                            exposed++;
                        }
                    }
                    catch { }
                }
            }

            string res = exposed > 0
                ? $"已一键揭穿 {itemName} 的 {exposed} 项虚标特征"
                : $"{itemName} 暂无可揭穿的假货问题";
            Notify(res, GeneralHelper.COLOR_GREEN);
            return res;
        }

        private static bool TryTriggerVisualConfront(GameItem item, InspectionReport rep)
        {
            if (item == null || rep.VisualIssueTags == null || rep.VisualIssueTags.Count == 0)
                return false;

            string primaryReason = rep.VisualIssueTags[0];
            Dialogue dlg = null;

            try
            {
                if (item.IsTag(InsCigaretteHelper.CIGARETTE_TAG))
                {
                    dlg = InsCigaretteHelper.CreateConfrontDialogue(primaryReason, item);
                }
                else if (item.IsTag(InsStampHelper.FOOD_STAMP_TAG))
                {
                    dlg = InsStampHelper.CreateConfrontDialogue(primaryReason, item);
                }
                else if (item.IsTag(InsInjectorHelper.INS_INJECTOR_TAG))
                {
                    dlg = InsInjectorHelper.CreateConfrontDialogue(primaryReason, item);
                }

                if (dlg != null && DialogUIManager.Instance != null)
                {
                    DialogUIManager.Instance.StartDialogue(dlg, false);
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[DeepSpaceQoL] Trigger visual confront error: {ex.Message}");
            }

            return false;
        }

        private static List<GameItem> CollectCounterInspectionTargets()
        {
            var result = new List<GameItem>();
            var seen = new HashSet<GameItem>();

            void AddInv(GameInventory inv)
            {
                if (inv == null || inv.childItems == null) return;
                foreach (var it in inv.childItems)
                {
                    if (it != null && seen.Add(it))
                        result.Add(it);
                }
            }

            var entry = EmporiumEntry.Instance;
            if (entry != null)
            {
                AddInv(entry.frontInvinvElement);
                AddInv(entry.backInvinvElement);
                AddInv(entry.backInvinvElementCounter);
            }

            if (PlayerStore.IsInstanceExist() && PlayerStore.Instance.currentNegociatedItem != null)
            {
                var cur = PlayerStore.Instance.currentNegociatedItem;
                if (seen.Add(cur)) result.Add(cur);
            }

            return result;
        }

        public static void Notify(string message, string hexColor)
        {
            try
            {
                if (StoreUIManager.Instance != null)
                    StoreUIManager.Instance.Notify(message, hexColor);
            }
            catch { }
        }
    }
}
