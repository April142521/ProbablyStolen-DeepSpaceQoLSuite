using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeepSpaceQoLSuite
{
    public static class CustomerMatcher
    {
        public class MatchCandidate
        {
            public GameItem Item;
            public string DisplayName;
            public string SourceLocation;
            public int EstimatedOffer;
            public bool FitsBudget;
            public bool IsGunOrderMatch;
            public int GunBonusCount;
            public int Score;
        }

        public class ClientSummary
        {
            public bool HasClient;
            public string Name;
            public string IntentLabel;
            public int RemainingBudget;
            public bool UseBudget;
            public bool RequireVariety;
            public bool NoContraband;
            public bool IsGunOrder;
            public bool IsBarter;
            public bool IsBuying;
            public StoreClient Client;
        }

        public static ClientSummary GetCurrentClientSummary()
        {
            var s = new ClientSummary();
            if (!PlayerStore.IsInstanceExist()) return s;
            var inst = PlayerStore.Instance.currentClientInstance;
            if (inst == null) return s;
            var client = inst.GetClientBlueprint();
            if (client == null) return s;

            s.HasClient = true;
            s.Client = client;
            s.Name = string.IsNullOrEmpty(client.displayName) ? client.identifier : client.displayName;
            s.RemainingBudget = client.GetBudget();
            s.UseBudget = client.useClientBudget;
            s.RequireVariety = client.isRequireVariety;
            s.NoContraband = client.noAcceptingContraband && !client.AcceptingContrabandOverride;
            s.IsGunOrder = client.gunOrderData != null;
            s.IsBarter = client.barterOffer != null;
            s.IsBuying = client.IsClientBuying();

            if (s.IsGunOrder)
                s.IntentLabel = "枪械定制订单";
            else if (s.IsBarter)
                s.IntentLabel = "以物易物";
            else if (s.IsBuying)
                s.IntentLabel = "收购商品";
            else if (client.IsClientSelling())
                s.IntentLabel = "出售商品给你";
            else
                s.IntentLabel = "特殊访客";

            return s;
        }

        public static List<MatchCandidate> FindMatchingItems()
        {
            var list = new List<MatchCandidate>();
            var summary = GetCurrentClientSummary();
            if (!summary.HasClient || summary.Client == null) return list;

            var client = summary.Client;
            var entry = EmporiumEntry.Instance;
            if (entry == null) return list;

            bool includeSmuggler = ModConfigStore.MatcherIncludeSmugglerBay == null || ModConfigStore.MatcherIncludeSmugglerBay.Value;
            bool includeShowcase = ModConfigStore.MatcherIncludeDisplayCase != null && ModConfigStore.MatcherIncludeDisplayCase.Value;
            bool skipImportant = ModConfigStore.MatcherSkipImportantItems == null || ModConfigStore.MatcherSkipImportantItems.Value;

            var scanned = new HashSet<GameItem>();
            var rawPool = new List<(GameItem item, string loc)>();

            // 收集主仓库及其子容器（含储物箱、走私箱）
            CollectOwnedItemsRecursive(entry.invElement, "主仓库", includeSmuggler, scanned, rawPool);

            // 可选收集展示柜
            if (includeShowcase)
            {
                CollectOwnedItemsRecursive(entry.showcaseElement, "展示柜", includeSmuggler, scanned, rawPool);
            }

            foreach (var (item, loc) in rawPool)
            {
                if (item == null) continue;
                if (!GeneralHelper.IsItemOwned(item)) continue;
                if (item.IsRootedInBackInv()) continue;
                if (GeneralHelper.IsItemLocked(item)) continue;

                // 跳过我们自己的核心道具与容器本身，避免误卖
                if (item.identifier == MegaSmugglerBay.ITEM_ID || item.identifier == IndustryAutomationEngine.HUB_ITEM_ID)
                    continue;

                if (skipImportant)
                {
                    if (item.IsTag(GeneralHelper.IMPORTANT_TAG)) continue;
                    if (item.IsTag(MachineryHelper.MACHINERY_TAG)) continue;
                    if (item.IsTag("CONTAINER_TAG") && HasAnyChildItems(item)) continue;
                    if (ContrabandHelper.IsBlockSearchContainer(item)) continue;
                }

                // 情况1：枪械订单客户
                if (client.gunOrderData != null)
                {
                    if (MatchesGunOrder(client.gunOrderData, item, out int bonusMet, out int reward))
                    {
                        list.Add(new MatchCandidate
                        {
                            Item = item,
                            DisplayName = item.GetDisplayName(true),
                            SourceLocation = loc,
                            EstimatedOffer = reward,
                            FitsBudget = true,
                            IsGunOrderMatch = true,
                            GunBonusCount = bonusMet,
                            Score = reward + bonusMet * 500
                        });
                    }
                    continue;
                }

                // 情况2：常规买货客户
                if (client.IsClientBuying())
                {
                    bool accepted = false;
                    try { accepted = client.IsClientBuyingThisItem(item); } catch { }
                    if (!accepted) continue;

                    // 排除客户会拒收的物品（如违禁品/危险水等）
                    bool refused = false;
                    try { refused = client.IsClientRefusingItem(item, false); } catch { }
                    if (refused) continue;

                    // 如果客户要求多样性且已经买过同类
                    if (client.isRequireVariety)
                    {
                        try
                        {
                            if (client.IsItemInVarietyList(item)) continue;
                        }
                        catch { }
                    }

                    int offer = EstimateSellPrice(item);
                    bool fitsBudget = !client.useClientBudget || offer <= client.GetBudget();

                    list.Add(new MatchCandidate
                    {
                        Item = item,
                        DisplayName = item.GetDisplayName(true),
                        SourceLocation = loc,
                        EstimatedOffer = offer,
                        FitsBudget = fitsBudget,
                        Score = (fitsBudget ? 100000 : 0) + offer
                    });
                }
            }

            list.Sort((a, b) => b.Score.CompareTo(a.Score));
            return list;
        }

        private static bool MatchesGunOrder(GunOrderData order, GameItem item, out int bonusMet, out int reward)
        {
            bonusMet = 0;
            reward = 0;
            if (order == null || item == null) return false;
            if (!item.HaveType("GUN") && !item.HaveType("WEAPON") && !item.IsTag("GUN_TAG"))
            {
                // 仍然让原版需求检测兜底，但非枪械直接快速排除
                try
                {
                    if (order.mandatoryRequirements != null && order.mandatoryRequirements.Count > 0)
                    {
                        foreach (var req in order.mandatoryRequirements)
                        {
                            if (req != null && !req.IsMet(item)) return false;
                        }
                    }
                    else
                    {
                        return false;
                    }
                }
                catch { return false; }
            }
            else
            {
                if (order.mandatoryRequirements != null)
                {
                    foreach (var req in order.mandatoryRequirements)
                    {
                        try
                        {
                            if (req != null && !req.IsMet(item)) return false;
                        }
                        catch { return false; }
                    }
                }
            }

            try
            {
                bonusMet = order.CountBonusMet(item);
                reward = order.GetTotalReward(item);
            }
            catch
            {
                reward = order.GetBaseReward();
            }
            return true;
        }

        private static int EstimateSellPrice(GameItem item)
        {
            try
            {
                if (NegociationUIManager.Instance != null)
                {
                    int val = NegociationUIManager.Instance.GetFinalOfferValue(item);
                    if (val > 0) return val;
                }
            }
            catch { }

            try
            {
                long v = item.GetNegociatedValue();
                if (v > 0) return (int)Math.Min(int.MaxValue, v);
            }
            catch { }

            try
            {
                long v = item.GetCurrentValue(true, true, true, false, 0);
                if (v > 0) return (int)Math.Min(int.MaxValue, v);
            }
            catch { }

            return (int)Math.Min(int.MaxValue, Math.Max(0, item.unitValue));
        }

        /// <summary>
        /// 将单件商品移动到后柜台（售卖台）
        /// </summary>
        public static bool MoveToSellCounter(GameItem item)
        {
            if (item == null || EmporiumEntry.Instance == null || EmporiumEntry.Instance.backInvinvElement == null)
                return false;

            if (item.IsRootedInBackInv()) return true;

            if (MegaSmugglerBay.SafeTryPlaceAll(EmporiumEntry.Instance.backInvinvElement, item))
            {
                try { NegociationUIManager.Instance?.RefreshUI(); } catch { }
                return true;
            }
            return false;
        }

        /// <summary>
        /// 一键智能按客户需求配货上台（支持预算优化与多样性去重）
        /// </summary>
        public static string AutoSelectBestForClient(bool singleBestOnly = false)
        {
            var summary = GetCurrentClientSummary();
            if (!summary.HasClient)
            {
                AppraisalAndFakeDetector.Notify("当前没有到店客户", GeneralHelper.COLOR_ORANGE);
                return "当前没有到店客户。";
            }

            if (!summary.IsBuying && !summary.IsGunOrder)
            {
                string msg = $"当前客户【{summary.Name}】不是买货客户 ({summary.IntentLabel})";
                AppraisalAndFakeDetector.Notify(msg, GeneralHelper.COLOR_ORANGE);
                return msg;
            }

            var matches = FindMatchingItems();
            if (matches.Count == 0)
            {
                string msg = $"仓库中未找到符合【{summary.Name}】需求的商品";
                AppraisalAndFakeDetector.Notify(msg, GeneralHelper.COLOR_ORANGE);
                return msg;
            }

            // 枪械订单或单选模式：只把最佳的那一件送上去
            if (singleBestOnly || summary.IsGunOrder || summary.Client.isMultiBuyDisabled)
            {
                var best = matches.FirstOrDefault(m => m.FitsBudget) ?? matches[0];
                if (MoveToSellCounter(best.Item))
                {
                    string msg = $"已为【{summary.Name}】摆上最佳商品: {best.DisplayName} (约 {best.EstimatedOffer} Cr)";
                    AppraisalAndFakeDetector.Notify(msg, GeneralHelper.COLOR_GREEN);
                    return msg;
                }
                AppraisalAndFakeDetector.Notify("后柜台空间不足，无法摆上商品", GeneralHelper.COLOR_RED);
                return "后柜台空间不足。";
            }

            // 多件智能配货：贴合客户剩余预算，同时遵守多样性要求
            bool respectBudget = ModConfigStore.MatcherRespectBudget == null || ModConfigStore.MatcherRespectBudget.Value;
            int alreadyOnCounter = EstimateCurrentBackCounterValue();
            int remaining = summary.UseBudget ? Math.Max(0, summary.RemainingBudget - alreadyOnCounter) : int.MaxValue;

            var chosen = new List<MatchCandidate>();
            var usedVarietyIds = new HashSet<string>();

            // 记录后柜台已有的物品 ID 用于多样性去重
            if (summary.RequireVariety && EmporiumEntry.Instance?.backInvinvElement?.childItems != null)
            {
                foreach (var existing in EmporiumEntry.Instance.backInvinvElement.childItems)
                {
                    if (existing != null && !string.IsNullOrEmpty(existing.identifier))
                        usedVarietyIds.Add(existing.identifier);
                }
            }

            foreach (var cand in matches)
            {
                if (summary.RequireVariety && !string.IsNullOrEmpty(cand.Item.identifier))
                {
                    if (usedVarietyIds.Contains(cand.Item.identifier)) continue;
                }

                if (respectBudget && summary.UseBudget)
                {
                    if (cand.EstimatedOffer > remaining) continue;
                }

                if (MoveToSellCounter(cand.Item))
                {
                    chosen.Add(cand);
                    if (summary.UseBudget) remaining -= cand.EstimatedOffer;
                    if (summary.RequireVariety && !string.IsNullOrEmpty(cand.Item.identifier))
                        usedVarietyIds.Add(cand.Item.identifier);

                    if (summary.UseBudget && remaining <= 0) break;
                    if (chosen.Count >= 12) break; // 防止一次塞爆柜台
                }
            }

            if (chosen.Count == 0)
            {
                // 如果预算太低一个都没装进去，给明确提示
                string msg = summary.UseBudget
                    ? $"匹配到 {matches.Count} 件商品，但均超出客户剩余预算 ({summary.RemainingBudget} Cr) 或柜台空间不足"
                    : "后柜台空间不足，无法放置匹配商品";
                AppraisalAndFakeDetector.Notify(msg, GeneralHelper.COLOR_ORANGE);
                return msg;
            }

            int totalOffer = chosen.Sum(c => c.EstimatedOffer);
            string doneMsg = $"已为【{summary.Name}】精选摆上 {chosen.Count} 件匹配商品，预估总价 {totalOffer} Cr";
            AppraisalAndFakeDetector.Notify(doneMsg, GeneralHelper.COLOR_GREEN);
            return doneMsg;
        }

        /// <summary>
        /// 一键收回后柜台上所有己方商品回主仓库（满则回超大走私箱）
        /// </summary>
        public static string RecallOwnedFromBackCounter()
        {
            var entry = EmporiumEntry.Instance;
            if (entry == null || entry.backInvinvElement == null || entry.invElement == null)
                return "当前不在店面中。";

            var items = entry.backInvinvElement.childItems.ToList();
            int moved = 0;
            foreach (var it in items)
            {
                if (it == null || !GeneralHelper.IsItemOwned(it)) continue;
                if (MegaSmugglerBay.SafeTryPlaceAll(entry.invElement, it))
                {
                    moved++;
                }
                else if (MegaSmugglerBay.TryStoreItemInAnyMegaBay(it))
                {
                    moved++;
                }
            }

            try { NegociationUIManager.Instance?.RefreshUI(); } catch { }
            string msg = moved > 0 ? $"已从后柜台收回 {moved} 件己方商品" : "后柜台没有可收回的己方商品";
            AppraisalAndFakeDetector.Notify(msg, GeneralHelper.COLOR_GREEN);
            return msg;
        }

        private static int EstimateCurrentBackCounterValue()
        {
            int sum = 0;
            var back = EmporiumEntry.Instance?.backInvinvElement;
            if (back == null || back.childItems == null) return 0;
            foreach (var it in back.childItems)
            {
                if (it != null && GeneralHelper.IsItemOwned(it))
                    sum += EstimateSellPrice(it);
            }
            return sum;
        }

        private static void CollectOwnedItemsRecursive(
            GraphNodeStorage root,
            string locationLabel,
            bool includeSmuggler,
            HashSet<GameItem> seen,
            List<(GameItem item, string loc)> output)
        {
            if (root == null) return;

            var directItems = new List<GameItem>();
            if (root is GameInventory inv && inv.childItems != null)
            {
                directItems.AddRange(inv.childItems);
            }

            foreach (var item in directItems)
            {
                if (item == null || !seen.Add(item)) continue;

                // 如果是机器，不深入机器内部零件/原料/电池槽，避免误把机器里的东西拿去卖
                if (item.IsTag(MachineryHelper.MACHINERY_TAG) ||
                    item.IsTag(AnimalCage.CAGE_TAG) ||
                    item.IsTag(MachineRAS.RAS_TAG) ||
                    item.IsTag(MachineHydroponic.HYDROPONIC_MACHINE_TAG))
                {
                    continue;
                }

                bool isSmuggler = ContrabandHelper.IsBlockSearchContainer(item);
                if (isSmuggler && !includeSmuggler)
                    continue;

                // 把物品本身加入候选
                output.Add((item, locationLabel));

                // 如果是普通储物容器或走私箱，递归进入其内部所有网格（包括多标签页 MachineryTabs）
                if (item.contentWindow != null && (item.IsTag("CONTAINER_TAG") || isSmuggler))
                {
                    string subLoc = isSmuggler
                        ? (item.identifier == MegaSmugglerBay.ITEM_ID ? "超大走私箱" : "走私箱")
                        : item.GetDisplayName(true);

                    foreach (var subInv in CollectAllInventoriesInWindow(item.contentWindow))
                    {
                        CollectOwnedItemsRecursive(subInv, subLoc, includeSmuggler, seen, output);
                    }
                }
            }
        }

        public static List<GameInventory> CollectAllInventoriesInWindow(PixelWindow window)
        {
            var list = new List<GameInventory>();
            if (window == null) return list;

            var visited = new HashSet<object>();
            CollectInventoriesFromElement(window.childElement, list, visited);
            return list;
        }

        private static void CollectInventoriesFromElement(PixelElement element, List<GameInventory> list, HashSet<object> visited)
        {
            if (element == null || !visited.Add(element)) return;

            if (element is GameInventory gi)
            {
                list.Add(gi);
                return;
            }

            if (element is MachineryTabs tabs)
            {
                for (int i = 0; i < tabs.count; i++)
                {
                    var page = tabs.GetPage(i);
                    CollectInventoriesFromElement(page, list, visited);
                }
                return;
            }

            if (element is MachineryIntake intake)
            {
                CollectInventoriesFromElement(intake.content, list, visited);
                return;
            }

            if (element is MachineryContainer mc)
            {
                var storages = new List<GraphNodeStorage>();
                mc.CollectStorage(storages);
                foreach (var s in storages)
                {
                    if (s is GameInventory inv && visited.Add(inv))
                        list.Add(inv);
                }
            }
        }

        private static bool HasAnyChildItems(GameItem container)
        {
            if (container?.contentWindow == null) return false;
            foreach (var inv in CollectAllInventoriesInWindow(container.contentWindow))
            {
                if (inv.childItems != null && inv.childItems.Count > 0) return true;
            }
            return false;
        }
    }
}
