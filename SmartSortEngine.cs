using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeepSpaceQoLSuite
{
    /// <summary>
    /// 增强型一键整理引擎：
    /// - 自动跳过模块舱（保留模块相邻加成布局）、动物笼、水产箱等特殊网格
    /// - 整理前先安全合并同一容器内允许堆叠的同类物品
    /// - 底层复用原版 InventorySortHelper.Sort，完整保留原版锚定锁定物品保护与撤销快照！
    /// </summary>
    public static class SmartSortEngine
    {
        public static bool IsProtectedSpecialGrid(GameGridInventory grid)
        {
            if (grid == null) return true;
            try
            {
                if (MachineHelper.IsModuleBay(grid)) return true;
                if (grid.IsTag(MachineRAS.RAS_TANK_GRID_TAG)) return true;

                var parentItem = grid.GetParentItem();
                if (parentItem != null)
                {
                    if (parentItem.IsTag(AnimalCage.CAGE_TAG)) return true;
                    if (parentItem.IsTag(MachineRAS.RAS_TAG)) return true;
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// 整理单个网格容器（可选先合并可堆叠项，再调用原版 InventorySortHelper.Sort）
        /// </summary>
        public static bool SortGrid(GameGridInventory grid, out int mergedStacks)
        {
            mergedStacks = 0;
            if (grid == null) return false;
            if (IsProtectedSpecialGrid(grid)) return false;
            if (!InventorySortHelper.CanSort(grid)) return false;

            bool mergeFirst = ModConfigStore.SortMergeStacksFirst == null || ModConfigStore.SortMergeStacksFirst.Value;
            bool bigFirst = ModConfigStore.SortBigItemsFirst == null || ModConfigStore.SortBigItemsFirst.Value;
            bool fromEnd = ModConfigStore.SortFromEnd != null && ModConfigStore.SortFromEnd.Value;

            if (mergeFirst)
            {
                mergedStacks = MergeCompatibleStacks(grid);
            }

            try
            {
                return InventorySortHelper.Sort(grid, bigFirst, fromEnd);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[DeepSpaceQoL] SortGrid error: {ex.Message}");
                return mergedStacks > 0;
            }
        }

        /// <summary>
        /// 安全合并同一网格内允许堆叠的同类物品（严格使用原版 GetIncompleteItemInventorySlot + SlotMarker.TryAcceptOnce）
        /// </summary>
        private static int MergeCompatibleStacks(GameGridInventory grid)
        {
            int mergedCount = 0;
            if (grid?.childItems == null || grid.childItems.Count < 2) return 0;

            var snapshot = grid.childItems.ToList();
            for (int i = snapshot.Count - 1; i >= 0; i--)
            {
                var source = snapshot[i];
                if (source == null || source.parentInventory != grid || source.unitCount <= 0) continue;
                if (GeneralHelper.IsItemLocked(source)) continue;

                try
                {
                    var slot = grid.GetIncompleteItemInventorySlot(source);
                    if (slot != null &&
                        slot.IsValid() &&
                        slot.targetItem != null &&
                        slot.targetItem != source &&
                        slot.numTransfer > 0)
                    {
                        int accepted = slot.TryAcceptOnce(slot.numTransfer);
                        if (accepted > 0)
                        {
                            mergedCount++;
                        }
                    }
                }
                catch { }
            }
            return mergedCount;
        }

        /// <summary>
        /// 快捷键 F9 默认行为：
        /// 如果当前有打开的浮窗容器（如箱子/走私箱），优先整理这些打开的窗口；
        /// 否则一键整理主仓库 + 后柜台！
        /// </summary>
        public static string SmartSortContext()
        {
            var openGrids = CollectVisibleFloatingGrids();
            if (openGrids.Count > 0)
            {
                int sorted = 0;
                int merged = 0;
                foreach (var g in openGrids)
                {
                    if (SortGrid(g, out int m))
                    {
                        sorted++;
                        merged += m;
                    }
                }
                string msg = sorted > 0
                    ? $"已一键整理当前打开的 {sorted} 个容器页面" + (merged > 0 ? $"（合并堆叠×{merged}）" : "")
                    : "当前打开的窗口没有可整理的普通容器";
                AppraisalAndFakeDetector.Notify(msg, GeneralHelper.COLOR_GREEN);
                return msg;
            }

            return SortMainAndBackCounter();
        }

        public static string SortMainAndBackCounter()
        {
            var entry = EmporiumEntry.Instance;
            if (entry == null) return "请先进入店面。";

            int sorted = 0;
            int merged = 0;
            if (SortGrid(entry.invElement, out int m1)) { sorted++; merged += m1; }
            if (SortGrid(entry.backInvinvElement, out int m2)) { sorted++; merged += m2; }

            string msg = sorted > 0
                ? $"已一键整理主仓库与柜台（{sorted} 个区域" + (merged > 0 ? $"，合并×{merged}" : "") + "）"
                : "主仓库与柜台无需整理或已锁定";
            AppraisalAndFakeDetector.Notify(msg, GeneralHelper.COLOR_GREEN);
            return msg;
        }

        public static string SortAllMegaSmugglerBays()
        {
            var bays = MegaSmugglerBay.FindAllOwnedMegaBays();
            if (bays.Count == 0)
            {
                AppraisalAndFakeDetector.Notify("尚未拥有超大走私箱", GeneralHelper.COLOR_ORANGE);
                return "尚未拥有超大走私箱。";
            }

            int sortedPages = 0;
            int merged = 0;
            foreach (var bay in bays)
            {
                foreach (var grid in MegaSmugglerBay.GetAllTabGrids(bay))
                {
                    if (SortGrid(grid, out int m))
                    {
                        sortedPages++;
                        merged += m;
                    }
                }
            }

            string msg = $"已整理 {bays.Count} 个超大走私箱的 {sortedPages} 个暗舱页面" + (merged > 0 ? $"（合并×{merged}）" : "");
            AppraisalAndFakeDetector.Notify(msg, GeneralHelper.COLOR_GREEN);
            return msg;
        }

        /// <summary>
        /// 一键整理全店：主仓库 + 后柜台 + 展示柜 + 全部普通储物箱/走私箱（自动跳过模块舱与养殖箱！）
        /// </summary>
        public static string SortEntireStore()
        {
            var entry = EmporiumEntry.Instance;
            if (entry == null) return "请先进入店面。";

            var grids = new HashSet<GameGridInventory>();
            if (entry.invElement != null) grids.Add(entry.invElement);
            if (entry.backInvinvElement != null) grids.Add(entry.backInvinvElement);
            if (entry.showcaseElement != null) grids.Add(entry.showcaseElement);

            if (PlayerStore.IsInstanceExist())
            {
                try
                {
                    var all = PlayerStore.Instance.FindAllItem(true);
                    if (all != null)
                    {
                        foreach (var it in all)
                        {
                            if (it == null || it.contentWindow == null) continue;
                            if (!it.IsTag("CONTAINER_TAG") && !ContrabandHelper.IsBlockSearchContainer(it))
                                continue;
                            if (it.IsTag(AnimalCage.CAGE_TAG) || it.IsTag(MachineRAS.RAS_TAG))
                                continue;

                            foreach (var inv in CustomerMatcher.CollectAllInventoriesInWindow(it.contentWindow))
                            {
                                if (inv is GameGridInventory g)
                                    grids.Add(g);
                            }
                        }
                    }
                }
                catch { }
            }

            int sorted = 0;
            int merged = 0;
            foreach (var g in grids)
            {
                if (SortGrid(g, out int m))
                {
                    sorted++;
                    merged += m;
                }
            }

            string msg = $"全店大整理完成：共整理 {sorted} 个容器页面" + (merged > 0 ? $"（合并堆叠×{merged}）" : "");
            AppraisalAndFakeDetector.Notify(msg, GeneralHelper.COLOR_GREEN);
            return msg;
        }

        private static List<GameGridInventory> CollectVisibleFloatingGrids()
        {
            var list = new List<GameGridInventory>();
            var seen = new HashSet<GameGridInventory>();

            var wh = WindowsHandler.current;
            if (wh == null || wh.visibleWindows == null) return list;

            var entry = EmporiumEntry.Instance;

            foreach (var win in wh.visibleWindows)
            {
                if (win == null || !win.IsVisible()) continue;
                // 排除常驻内置主仓库/前柜台/后柜台/展示柜窗口，只抓浮动打开的容器窗口
                if (entry != null && (
                    win == entry.invWindow ||
                    win == entry.frontInvWindow ||
                    win == entry.backInvWindow ||
                    win == entry.showcaseWindow))
                {
                    continue;
                }

                foreach (var inv in CustomerMatcher.CollectAllInventoriesInWindow(win))
                {
                    if (inv is GameGridInventory g && !IsProtectedSpecialGrid(g) && seen.Add(g))
                    {
                        list.Add(g);
                    }
                }
            }

            return list;
        }
    }
}
