using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeepSpaceQoLSuite
{
    /// <summary>
    /// 拾荒最大价值一键打包器（2D 网格多策略装箱 + 口袋协同价值最大化求解器）：
    /// - 精准识别当前装备的背包（含多格/多页/技师模块化背包）以及左/右口袋
    /// - 完整保护随身带出门的重要物品、锁定物品、拾荒扫描仪、工具等绝不被丢弃
    /// - 在内存中对 2D 不规则物品形状 + 0°/90°/180°/270° 旋转进行多策略装箱竞赛：
    ///   1) 单格价值密度优先
    ///   2) 总价值优先
    ///   3) 混合密度 value / sqrt(area) 优先
    ///   4) 大件高价锚定 + 剩余空间高密度填充（逐一尝试前 8 大高价单品作为必选锚点）
    ///   5) 左右单槽口袋优先承接“大体积高总价但密度偏低”的单品，释放背包网格塞入更多高密度小件！
    /// - 支持“全局最优置换模式”（用地上高价战利品替换背包里便宜战利品，并将被替换者安全放回地面，绝不吞物！）
    /// </summary>
    public static class ScavengeOptimizer
    {
        private class LootCandidate
        {
            public GameItem Item;
            public long Value;
            public int Cells;
            public double Density;
            public bool OriginallyInCarry;
            public GameInventory OriginalInventory;
            public GridShape BaseShape;
        }

        private class SimGrid
        {
            public GameGridInventory Inventory;
            public GridShape InvShape;
            public int Width;
            public int Height;
            public byte[,] Occupied;
            public List<GameItem> FixedItems = new List<GameItem>();

            public SimGrid CloneFresh()
            {
                var c = new SimGrid
                {
                    Inventory = Inventory,
                    InvShape = InvShape,
                    Width = Width,
                    Height = Height,
                    Occupied = (byte[,])Occupied.Clone(),
                    FixedItems = FixedItems
                };
                return c;
            }
        }

        private class PackingPlan
        {
            public long TotalValue;
            public List<(LootCandidate cand, GameGridInventory targetGrid)> GridAssignments = new List<(LootCandidate, GameGridInventory)>();
            public List<(LootCandidate cand, GameSlotInventory targetPocket)> PocketAssignments = new List<(LootCandidate, GameSlotInventory)>();
            public HashSet<GameItem> ChosenItems = new HashSet<GameItem>();
        }

        public static bool IsInScavengeContext()
        {
            var entry = EmporiumEntry.Instance;
            if (entry == null) return false;
            try
            {
                if (ModHelper.IsOutsideStore()) return true;
            }
            catch { }

            return entry.afterhourWindow != null && entry.afterhourWindow.IsVisible();
        }

        /// <summary>
        /// 一键挑选当前背包与口袋下能带走的最大价值拾荒物品！
        /// </summary>
        public static string PackMaxValueLoot()
        {
            var entry = EmporiumEntry.Instance;
            if (entry == null || entry.afterhourInventory == null)
            {
                string m = "当前不在外出拾荒界面中";
                AppraisalAndFakeDetector.Notify(m, GeneralHelper.COLOR_ORANGE);
                return m;
            }

            if (!IsInScavengeContext() && (entry.afterhourInventory.childItems == null || entry.afterhourInventory.childItems.Count == 0))
            {
                string m = "当前不在拾荒场景且地面没有拾荒物品";
                AppraisalAndFakeDetector.Notify(m, GeneralHelper.COLOR_ORANGE);
                return m;
            }

            bool allowSwap = ModConfigStore.ScavAllowSwapWithBackpack == null || ModConfigStore.ScavAllowSwapWithBackpack.Value;
            bool usePockets = ModConfigStore.ScavUsePockets == null || ModConfigStore.ScavUsePockets.Value;
            bool protectTools = ModConfigStore.ScavProtectCarriedTools == null || ModConfigStore.ScavProtectCarriedTools.Value;

            // 1. 收集所有可用的“可带走背包网格”和“空闲左右口袋”
            var carryGrids = new List<GameGridInventory>();
            var availablePockets = new List<GameSlotInventory>();
            var carriedGridSet = new HashSet<GameInventory>();

            CollectCarryContainers(entry, usePockets, carryGrids, availablePockets, carriedGridSet);

            if (carryGrids.Count == 0 && availablePockets.Count == 0)
            {
                string m = "未检测到已装备的背包或可用口袋，请先装备背包！";
                AppraisalAndFakeDetector.Notify(m, GeneralHelper.COLOR_RED);
                return m;
            }

            // 2. 收集地面拾荒物品
            var groundItems = new List<GameItem>();
            var groundInv = entry.afterhourInventory;
            if (groundInv.childItems != null)
            {
                foreach (var it in groundInv.childItems)
                {
                    if (it != null && !GeneralHelper.IsItemLocked(it))
                        groundItems.Add(it);
                }
            }

            // 3. 收集背包/口袋中可参与优化置换的普通战利品 vs 必须原地保护的物品
            var candidates = new List<LootCandidate>();
            var protectedByGrid = new Dictionary<GameGridInventory, List<GameItem>>();
            var swappableCarried = new List<LootCandidate>();

            foreach (var g in carryGrids)
            {
                protectedByGrid[g] = new List<GameItem>();
                if (g.childItems == null) continue;
                foreach (var it in g.childItems)
                {
                    if (it == null) continue;
                    bool isProtected = !allowSwap || IsProtectedCarriedItem(it, protectTools);
                    if (isProtected)
                    {
                        protectedByGrid[g].Add(it);
                    }
                    else
                    {
                        var c = BuildCandidate(it, true, g);
                        candidates.Add(c);
                        swappableCarried.Add(c);
                    }
                }
            }

            // 检查左右口袋：若口袋非空且是普通战利品，在置换模式下也可参与全局最优，否则锁死不作为空口袋
            var freePockets = new List<GameSlotInventory>();
            foreach (var p in availablePockets)
            {
                if (p == null) continue;
                var cur = p.childItem;
                if (cur == null)
                {
                    freePockets.Add(p);
                }
                else if (allowSwap && !IsProtectedCarriedItem(cur, protectTools) && cur.contentWindow == null)
                {
                    var c = BuildCandidate(cur, true, p);
                    candidates.Add(c);
                    swappableCarried.Add(c);
                    freePockets.Add(p);
                }
            }

            // 加入地面物品作为候选
            foreach (var gItem in groundItems)
            {
                candidates.Add(BuildCandidate(gItem, false, groundInv));
            }

            if (groundItems.Count == 0 && !allowSwap)
            {
                string m = "地面上当前没有待拾取的物品";
                AppraisalAndFakeDetector.Notify(m, GeneralHelper.COLOR_ORANGE);
                return m;
            }

            if (candidates.Count == 0)
            {
                string m = "当前没有可打包的拾荒物品";
                AppraisalAndFakeDetector.Notify(m, GeneralHelper.COLOR_ORANGE);
                return m;
            }

            // 4. 构建内存 2D 网格基准占用图（先标记所有受保护物品的占位）
            var baseSimGrids = new List<SimGrid>();
            foreach (var g in carryGrids)
            {
                baseSimGrids.Add(BuildBaseSimGrid(g, protectedByGrid[g]));
            }

            // 5. 运行多策略 2D 装箱 + 口袋价值最大化竞赛，找出总价值最高方案！
            var bestPlan = SolveBestPackingPlan(candidates, baseSimGrids, freePockets);
            if (bestPlan == null || bestPlan.ChosenItems.Count == 0)
            {
                string m = "当前背包与口袋剩余空间不足，无法装入地面任何物品";
                AppraisalAndFakeDetector.Notify(m, GeneralHelper.COLOR_ORANGE);
                return m;
            }

            // 6. 检查是否真的比当前包内已带走的更有价值（防止无意义来回挪动）
            long currentCarriedSwappableValue = swappableCarried.Sum(c => c.Value);
            bool anyNewFromGround = bestPlan.ChosenItems.Any(it => it.parentInventory == groundInv);
            if (!anyNewFromGround && bestPlan.TotalValue <= currentCarriedSwappableValue)
            {
                string m = $"当前背包已经是最大价值组合（可置换战利品估值 {currentCarriedSwappableValue} Cr）";
                AppraisalAndFakeDetector.Notify(m, GeneralHelper.COLOR_GREEN);
                return m;
            }

            // 7. 安全执行物品迁移：
            // 7a. 先把背包/口袋中【不再被选中】的便宜战利品安全放回地面（地面放不下则保留在包里绝不丢弃！）
            int swappedOut = 0;
            foreach (var sc in swappableCarried)
            {
                if (bestPlan.ChosenItems.Contains(sc.Item)) continue;
                if (MegaSmugglerBay.SafeTryPlaceAll(groundInv, sc.Item))
                {
                    swappedOut++;
                }
            }

            // 7b. 如果背包需要重排以腾出连续大块空间，先整理一次背包各网格
            foreach (var g in carryGrids)
            {
                try
                {
                    if (InventorySortHelper.CanSort(g))
                        InventorySortHelper.Sort(g, true, false);
                }
                catch { }
            }

            // 7c. 把需要跨网格重排的选中物品先放进目标网格或口袋；优先放口袋的大件，再放大件进背包网格！
            int newlyPicked = 0;
            long packedValue = 0;

            foreach (var (cand, pocket) in bestPlan.PocketAssignments)
            {
                if (cand.Item == null) continue;
                if (cand.Item.parentInventory == pocket)
                {
                    packedValue += cand.Value;
                    continue;
                }
                if (pocket.childItem == null && MegaSmugglerBay.SafeTryPlaceAll(pocket, cand.Item))
                {
                    if (!cand.OriginallyInCarry) newlyPicked++;
                    packedValue += cand.Value;
                }
            }

            // 按面积从大到小、再按价值从高到低依次置入背包网格（先整理再放可极大降低碎片失败率）
            var gridOrder = bestPlan.GridAssignments
                .OrderByDescending(x => x.cand.Cells)
                .ThenByDescending(x => x.cand.Value)
                .ToList();

            foreach (var (cand, targetGrid) in gridOrder)
            {
                if (cand.Item == null) continue;
                if (carriedGridSet.Contains(cand.Item.parentInventory))
                {
                    packedValue += cand.Value;
                    continue;
                }

                // 优先放进求解器指定的网格，若因动态布局冲突再尝试其他带走网格或空口袋
                bool placed = MegaSmugglerBay.SafeTryPlaceAll(targetGrid, cand.Item);
                if (!placed)
                {
                    foreach (var altGrid in carryGrids)
                    {
                        if (altGrid == targetGrid) continue;
                        if (MegaSmugglerBay.SafeTryPlaceAll(altGrid, cand.Item))
                        {
                            placed = true;
                            break;
                        }
                    }
                }
                if (!placed)
                {
                    foreach (var p in freePockets)
                    {
                        if (p.childItem == null && MegaSmugglerBay.SafeTryPlaceAll(p, cand.Item))
                        {
                            placed = true;
                            break;
                        }
                    }
                }

                if (placed)
                {
                    if (!cand.OriginallyInCarry) newlyPicked++;
                    packedValue += cand.Value;
                }
            }

            // 7d. 最后将所有背包网格整齐收纳一次，美观又紧凑
            foreach (var g in carryGrids)
            {
                try
                {
                    if (InventorySortHelper.CanSort(g))
                        InventorySortHelper.Sort(g, true, false);
                }
                catch { }
            }

            string summary = swappedOut > 0
                ? $"[拾荒最优打包] 新装入 {newlyPicked} 件、置换出 {swappedOut} 件低价品，当前随身战利品总估值 ≈ {packedValue} Cr"
                : $"[拾荒最优打包] 已精选装入 {newlyPicked} 件最高价值物品，随身战利品总估值 ≈ {packedValue} Cr";
            AppraisalAndFakeDetector.Notify(summary, GeneralHelper.COLOR_GREEN);
            return summary;
        }

        private static void CollectCarryContainers(
            EmporiumEntry entry,
            bool usePockets,
            List<GameGridInventory> carryGrids,
            List<GameSlotInventory> availablePockets,
            HashSet<GameInventory> carriedSet)
        {
            void AddWindowGrids(PixelWindow win)
            {
                if (win == null) return;
                foreach (var inv in CustomerMatcher.CollectAllInventoriesInWindow(win))
                {
                    if (inv is GameGridInventory g && !SmartSortEngine.IsProtectedSpecialGrid(g) && carriedSet.Add(g))
                    {
                        carryGrids.Add(g);
                    }
                }
            }

            // 1. 装备的主背包（支持多页背包 / 模块化技师背包）
            var bp = entry.afterhourPocketSlotInvBackpack?.childItem;
            if (bp != null && bp.contentWindow != null)
            {
                AddWindowGrids(bp.contentWindow);
            }

            // 2. 左/右口袋：如果口袋里放的是腰包/小容器，则把小容器里的网格也加入；否则口袋本身作为 1 格单槽
            if (usePockets)
            {
                var pockets = new[] { entry.afterhourPocketSlotInvLeft, entry.afterhourPocketSlotInvRight };
                foreach (var p in pockets)
                {
                    if (p == null) continue;
                    var itemInPocket = p.childItem;
                    if (itemInPocket != null && itemInPocket.contentWindow != null && itemInPocket.IsTag("CONTAINER_TAG"))
                    {
                        AddWindowGrids(itemInPocket.contentWindow);
                    }
                    else
                    {
                        availablePockets.Add(p);
                        carriedSet.Add(p);
                    }
                }
            }
        }

        private static bool IsProtectedCarriedItem(GameItem item, bool protectTools)
        {
            if (item == null) return true;
            if (GeneralHelper.IsItemLocked(item)) return true;
            if (item.IsTag(GeneralHelper.IMPORTANT_TAG)) return true;
            if (item.identifier == MegaSmugglerBay.ITEM_ID ||
                item.identifier == IndustryAutomationEngine.HUB_ITEM_ID ||
                item.identifier == SmartProductionEngine.MODULE_ITEM_ID)
                return true;

            if (protectTools)
            {
                if (item.IsTag(ScavHelper.SCAV_TOKEN_TAG)) return true;
                if (item.IsTag("CONTAINER_TAG") || ContrabandHelper.IsBlockSearchContainer(item)) return true;
                if (item.IsTag("BACKPACK_TAG")) return true;
                if (item.HaveType("TOOL") || item.HaveType("EQUIPMENT") || item.HaveType("KEY_ITEM")) return true;
                if (item.identifier != null)
                {
                    string id = item.identifier.ToLowerInvariant();
                    if (id.Contains("scanner") || id.Contains("crowbar") || id.Contains("flashlight") || id.Contains("backpack") || id.Contains("key"))
                        return true;
                }
            }

            return false;
        }

        private static LootCandidate BuildCandidate(GameItem item, bool fromCarry, GameInventory origInv)
        {
            long val = EvaluateLootValue(item);
            int cells = 1;
            try
            {
                cells = Math.Max(1, item.GetModifiedItemSize());
            }
            catch
            {
                if (item.modifiedShape != null)
                    cells = Math.Max(1, item.modifiedShape.width * item.modifiedShape.height);
            }

            return new LootCandidate
            {
                Item = item,
                Value = val,
                Cells = cells,
                Density = (double)val / cells,
                OriginallyInCarry = fromCarry,
                OriginalInventory = origInv,
                BaseShape = item.modifiedShape ?? item.shape
            };
        }

        /// <summary>
        /// 精准评估拾荒物品价值（兼顾鉴定品真值、水价、容器含子物品总价与违禁品估值）
        /// </summary>
        public static long EvaluateLootValue(GameItem item)
        {
            if (item == null) return 0;

            long best = 0;

            // 1. 鉴定品直接取真实估值
            if (item.IsTag(AppraisalHelper.APPRAISAL_ITEM))
            {
                try
                {
                    int appVal = AppraisalHelper.GetCorrectBaseValue(item);
                    if (appVal > best) best = appVal;
                }
                catch { }
            }

            // 2. 水容器价值
            if (item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG))
            {
                try
                {
                    int waterVal = WaterHelper.GetContainerPrice(item);
                    if (waterVal > best) best = waterVal;
                }
                catch { }
            }

            // 3. 标准综合价值（包含容器内子物品总价）
            try
            {
                long curVal = item.GetCurrentValue(true, true, true, false, 0);
                if (curVal > best) best = curVal;
            }
            catch { }

            try
            {
                long baseVal = item.GetBaseValue();
                if (baseVal > best) best = baseVal;
            }
            catch { }

            if (item.unitValue > best) best = item.unitValue;

            return Math.Max(0, best);
        }

        private static SimGrid BuildBaseSimGrid(GameGridInventory inv, List<GameItem> fixedItems)
        {
            var invShape = inv.inventoryShape;
            int w = invShape.width;
            int h = invShape.height;
            var occ = new byte[w, h];

            // 标记容器本身的不可用墙格
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (invShape.Get(x, y) != 0)
                        occ[x, y] = 1;
                }
            }

            // 标记所有必须保留在原位的受保护物品
            foreach (var it in fixedItems)
            {
                var sh = it.modifiedShape;
                if (sh == null) continue;
                for (int gy = sh.minY; gy <= sh.maxY; gy++)
                {
                    for (int gx = sh.minX; gx <= sh.maxX; gx++)
                    {
                        if (gx >= 0 && gx < w && gy >= 0 && gy < h && sh.Get(gx, gy) > 0)
                            occ[gx, gy] = 1;
                    }
                }
            }

            return new SimGrid
            {
                Inventory = inv,
                InvShape = invShape,
                Width = w,
                Height = h,
                Occupied = occ,
                FixedItems = fixedItems
            };
        }

        /// <summary>
        /// 多策略 2D 装箱 + 口袋协同求解竞赛：对比多种排序策略与高价大件锚定，选出总价值最高解！
        /// </summary>
        private static PackingPlan SolveBestPackingPlan(
            List<LootCandidate> allCandidates,
            List<SimGrid> baseGrids,
            List<GameSlotInventory> freePockets)
        {
            var valid = allCandidates.Where(c => c.Item != null && c.Value > 0).ToList();
            if (valid.Count == 0) valid = allCandidates.Where(c => c.Item != null).ToList();

            var orderings = new List<List<LootCandidate>>();

            // 策略1：单格价值密度优先（高密度小件之王）
            orderings.Add(valid.OrderByDescending(c => c.Density).ThenByDescending(c => c.Value).ToList());

            // 策略2：单品总价值优先（高总价大件之王）
            orderings.Add(valid.OrderByDescending(c => c.Value).ThenByDescending(c => c.Density).ToList());

            // 策略3：黄金折中权重 value / sqrt(cells)
            orderings.Add(valid.OrderByDescending(c => c.Value / Math.Sqrt(c.Cells)).ThenByDescending(c => c.Value).ToList());

            // 策略4：价值 / (cells^0.75)
            orderings.Add(valid.OrderByDescending(c => c.Value / Math.Pow(c.Cells, 0.75)).ThenByDescending(c => c.Value).ToList());

            // 策略5：高价值大件优先避免碎片，再按密度
            orderings.Add(valid.OrderByDescending(c => c.Cells).ThenByDescending(c => c.Value).ToList());

            // 策略6：对 Top-8 高总价物品逐一作为“必选锚定大件”，剩余空间全部按密度填充！
            var topByValue = valid.OrderByDescending(c => c.Value).Take(8).ToList();
            var densitySorted = orderings[0];
            foreach (var anchor in topByValue)
            {
                var anchored = new List<LootCandidate>(valid.Count) { anchor };
                foreach (var c in densitySorted)
                {
                    if (c != anchor) anchored.Add(c);
                }
                orderings.Add(anchored);
            }

            PackingPlan best = null;

            foreach (var ordering in orderings)
            {
                // A) 口袋策略1：优先把大体积高总价单件放入左右空口袋，再把其余物品装入背包网格
                var planPocketFirst = SimulateSingleRun(ordering, baseGrids, freePockets, pocketBigHighValueFirst: true);
                if (best == null || planPocketFirst.TotalValue > best.TotalValue)
                    best = planPocketFirst;

                // B) 口袋策略2：先填满背包网格，装不进网格的高价值物品再塞进左右空口袋
                var planGridFirst = SimulateSingleRun(ordering, baseGrids, freePockets, pocketBigHighValueFirst: false);
                if (best == null || planGridFirst.TotalValue > best.TotalValue)
                    best = planGridFirst;
            }

            return best;
        }

        private static PackingPlan SimulateSingleRun(
            List<LootCandidate> orderedCandidates,
            List<SimGrid> baseGrids,
            List<GameSlotInventory> freePockets,
            bool pocketBigHighValueFirst)
        {
            var plan = new PackingPlan();
            var simGrids = baseGrids.Select(g => g.CloneFresh()).ToList();
            var remainingPockets = new List<GameSlotInventory>(freePockets);
            var used = new HashSet<LootCandidate>();

            // 模式 A：先用左右口袋吞掉“体积大 (>= 3 格) 且总价值高”的单品，极大释放背包网格！
            if (pocketBigHighValueFirst && remainingPockets.Count > 0)
            {
                var pocketTargets = orderedCandidates
                    .Where(c => c.Cells >= 3)
                    .OrderByDescending(c => c.Value)
                    .ToList();

                foreach (var cand in pocketTargets)
                {
                    if (remainingPockets.Count == 0) break;
                    var matchedPocket = FindCompatiblePocket(remainingPockets, cand.Item);
                    if (matchedPocket != null)
                    {
                        remainingPockets.Remove(matchedPocket);
                        used.Add(cand);
                        plan.PocketAssignments.Add((cand, matchedPocket));
                        plan.ChosenItems.Add(cand.Item);
                        plan.TotalValue += cand.Value;
                    }
                }
            }

            // 填充 2D 背包网格
            foreach (var cand in orderedCandidates)
            {
                if (used.Contains(cand)) continue;
                bool placedInGrid = false;

                foreach (var sg in simGrids)
                {
                    if (!MayAcceptInGrid(sg.Inventory, cand.Item)) continue;
                    if (TryPlaceInSimGrid(sg, cand.BaseShape))
                    {
                        used.Add(cand);
                        plan.GridAssignments.Add((cand, sg.Inventory));
                        plan.ChosenItems.Add(cand.Item);
                        plan.TotalValue += cand.Value;
                        placedInGrid = true;
                        break;
                    }
                }

                // 如果网格塞不进去，且还有空闲口袋，直接塞进口袋！
                if (!placedInGrid && remainingPockets.Count > 0)
                {
                    var matchedPocket = FindCompatiblePocket(remainingPockets, cand.Item);
                    if (matchedPocket != null)
                    {
                        remainingPockets.Remove(matchedPocket);
                        used.Add(cand);
                        plan.PocketAssignments.Add((cand, matchedPocket));
                        plan.ChosenItems.Add(cand.Item);
                        plan.TotalValue += cand.Value;
                    }
                }
            }

            return plan;
        }

        private static GameSlotInventory FindCompatiblePocket(List<GameSlotInventory> pockets, GameItem item)
        {
            foreach (var p in pockets)
            {
                if (MayAcceptInInventory(p, item))
                    return p;
            }
            return null;
        }

        private static bool MayAcceptInGrid(GameGridInventory inv, GameItem item)
        {
            return MayAcceptInInventory(inv, item);
        }

        private static bool MayAcceptInInventory(GameInventory inv, GameItem item)
        {
            if (inv == null || item == null) return false;
            if (inv.IsInsertLocked()) return false;
            try
            {
                if (inv.mayInventoryAddItemFunc != null && !inv.mayInventoryAddItemFunc(item, inv))
                    return false;
                if (item.mayInventoryAddItemFunc != null && !item.mayInventoryAddItemFunc(item, inv))
                    return false;
            }
            catch { return false; }
            return true;
        }

        private static bool TryPlaceInSimGrid(SimGrid sg, GridShape baseShape)
        {
            if (baseShape == null) return false;

            // 尝试 0° 与 90°（若非对称再试 180° 与 270°）
            int[] oris = (baseShape.width == baseShape.height) ? new[] { 0, 1, 2, 3 } : new[] { 0, 1, 2, 3 };
            foreach (int ori in oris)
            {
                var probe = new GridShapeBuilder(baseShape).SetOrientation(ori);
                int pw = probe.globalWidth;
                int ph = probe.globalHeight;
                if (pw > sg.Width || ph > sg.Height) continue;

                for (int y = 0; y <= sg.Height - ph; y++)
                {
                    for (int x = 0; x <= sg.Width - pw; x++)
                    {
                        probe.SetPosition(x, y);
                        if (FitsSimGrid(sg, probe))
                        {
                            MarkSimGrid(sg, probe);
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private static bool FitsSimGrid(SimGrid sg, GridShape shape)
        {
            for (int gy = shape.minY; gy <= shape.maxY; gy++)
            {
                for (int gx = shape.minX; gx <= shape.maxX; gx++)
                {
                    if (shape.Get(gx, gy) > 0)
                    {
                        if (gx < 0 || gx >= sg.Width || gy < 0 || gy >= sg.Height)
                            return false;
                        if (sg.Occupied[gx, gy] != 0)
                            return false;
                    }
                }
            }
            return true;
        }

        private static void MarkSimGrid(SimGrid sg, GridShape shape)
        {
            for (int gy = shape.minY; gy <= shape.maxY; gy++)
            {
                for (int gx = shape.minX; gx <= shape.maxX; gx++)
                {
                    if (shape.Get(gx, gy) > 0)
                    {
                        sg.Occupied[gx, gy] = 1;
                    }
                }
            }
        }
    }
}
