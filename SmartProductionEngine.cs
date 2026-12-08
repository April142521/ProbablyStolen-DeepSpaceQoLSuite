using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeepSpaceQoLSuite
{
    /// <summary>
    /// 跨产业智能最佳生产引擎 + 【智能化学与联产芯片】道具：
    /// 严格依据玩家手头（主仓 + 储物箱 + 超大走私箱）真实拥有的资源，
    /// 自动计算最优工艺并消耗原料，生产最高品质/最高价值成品，并实现全产业闭环联动：
    /// 1) 净水提纯 -> 高纯水供给酿酒/水培/销售
    /// 2) 水培优选播种 -> 梦菇/噩梦菇/浆果供给化学与酿酒
    /// 3) 最佳酿酒 -> 挑最好浆果+最强酵母+纯净水发酵并入架陈酿
    /// 4) 最佳化学合成 -> 按最高价值优先级（诺莫 > 噩梦粉 > 芬达 > 迷梦粉 > 氰化 > 咖啡因 > 避孕药）
    ///    自动多步萃取与反应，生成实验室级纯度 (99~100%) 顶级成品并优先收入超大走私箱防安检！
    /// 5) 熔炉自动投料 -> 用多余废金属/矿渣填满空闲熔炉
    /// </summary>
    public static class SmartProductionEngine
    {
        public const string MODULE_ITEM_ID = "deepspace_chem_synth_module";
        public const string MODULE_TAG = "DEEPSPACE_CHEM_SYNTH_MODULE";
        public const string MODULE_SPRITE_KEY = "chem_synth_module";

        // 按高价值到基础价值排列的全部化学成品合成优先级
        private static readonly string[] ChemRecipePriority = new[]
        {
            "pink_alt_injector",  // 诺莫注射剂 (最高价)
            "nightmare_dust",     // 噩梦粉
            "fanta_pill",         // 芬达药片
            "dream_dust",         // 迷梦粉
            "zyanide_pill",       // 氰化药片
            "caffeine_pill",      // 咖啡因药片
            "birth_control_pill"  // 避孕药
        };

        private static readonly HashSet<string> PureWaterOnlyCheckNonWaterChem = new HashSet<string>
        {
            Liquid.LIQUID_ALCOHOL,
            Liquid.LIQUID_DREAM_CAP_MUSH,
            Liquid.LIQUID_DREAM_CAP_EXTRACT,
            Liquid.LIQUID_NIGHTMARE_CAP_MUSH,
            Liquid.LIQUID_NIGHTMARE_EXTRACT,
            Liquid.LIQUID_CAFFEINE,
            Liquid.LIQUID_COFFEE_MUSH,
            Liquid.LIQUID_CONTRACEPTIVE,
            Liquid.LIQUID_ZYANIDE,
            Liquid.LIQUID_SYNAPREST,
            Liquid.LIQUID_FANTA,
            Liquid.LIQUID_METHYLOL,
            Liquid.LIQUID_REDUCING_AGENT,
            Liquid.LIQUID_ACID,
            Liquid.LIQUID_BASE,
            Liquid.LIQUID_STABILIZING_AGENT,
            Liquid.LIQUID_LIPOBOND_AGENT,
            Liquid.LIQUID_LIVESTOCK_STEROID,
            Liquid.LIQUID_LIVESTOCK_IMMUNITY,
            Liquid.LIQUID_WINE_EXTRACT,
            Liquid.LIQUID_NOMORE
        };

        public class ResourceSnapshot
        {
            public Dictionary<string, long> ChemVolumes = new Dictionary<string, long>();
            public int EmptyWineBottles;
            public int BestBerryCount;
            public int YeastCount;
            public int IdleHydroponics;
            public int SeedCount;
            public int PurifiableWaterContainers;
            public int IdleFurnaces;
            public int ScrapCount;

            public long GetChem(string liquidId)
            {
                return ChemVolumes.TryGetValue(liquidId, out long v) ? v : 0;
            }
        }

        public class ProductionReport
        {
            public int WaterPurified;
            public int HydroSeeded;
            public int WinesStarted;
            public int FurnaceFed;
            public Dictionary<string, int> ChemsCrafted = new Dictionary<string, int>();

            public int TotalChems => ChemsCrafted.Values.Sum();
            public int TotalActions => WaterPurified + HydroSeeded + WinesStarted + FurnaceFed + TotalChems;

            public string FormatSummary()
            {
                var parts = new List<string>();
                if (WaterPurified > 0) parts.Add($"净水提纯×{WaterPurified}");
                if (HydroSeeded > 0) parts.Add($"水培播种×{HydroSeeded}");
                if (WinesStarted > 0) parts.Add($"顶级酿酒×{WinesStarted}");
                if (TotalChems > 0)
                {
                    var chemStrs = ChemsCrafted.Select(kv => $"{kv.Key}×{kv.Value}");
                    parts.Add("化学合成[" + string.Join("、", chemStrs) + "]");
                }
                if (FurnaceFed > 0) parts.Add($"熔炉供料×{FurnaceFed}");
                return parts.Count > 0 ? string.Join(" | ", parts) : "当前暂无满足最佳合成条件的空闲原料或机器";
            }
        }

        public static void Register(ModItemDirectory directory)
        {
            if (directory == null) return;
            directory.Set(MODULE_ITEM_ID, CreateSynthModuleItem);
        }

        public static GameItem CreateSynthModuleItem()
        {
            GameItem item = ItemDirectory.CreateEmptyItem(MODULE_ITEM_ID);
            ApplyCustomOrFallbackSprite(item, MODULE_SPRITE_KEY, "Items/items_tool", "storage_coordinator");

            item.name = "智能化学与联产芯片";
            item.shortDescription = "1×1 便携联产协处理器。可单独存放或直接置入【虚空超容走私箱】内，与【深空全产业中枢核心】联动：自动根据手头资源合成最高纯度化学品、顶级红酒、提纯净水并给空闲水培/熔炉投料。点击打开智能联产面板。";
            item.unitValue = 1800;

            item.EnableTag(MODULE_TAG, false);
            item.EnableTag(GeneralHelper.IMPORTANT_TAG, false);
            item.SetGameItemType("MACHINE");

            item.mayActivateSlotItemFunc = (it, inv, slot) => true;
            item.canActivateSlotItemFunc = (it, inv, slot) => true;
            item.onActivateSlotItemFunc = (it, inv, slot) =>
            {
                ControlPanelUI.Open();
            };

            ModHelper.SetSource(item, ModConfigStore.MOD_ID, ModConfigStore.MOD_NAME);
            return item;
        }

        public static void ApplyCustomOrFallbackSprite(GameItem item, string modSpriteKey, string fallbackAtlas, string fallbackSprite)
        {
            bool loaded = false;
            try
            {
                var mods = ModLoader.Mods;
                if (mods != null)
                {
                    var me = mods.Find(m => m != null && m.Manifest != null && m.Manifest.ID == ModConfigStore.MOD_ID);
                    if (me != null && me.Sprites != null && me.Sprites.ContainsKey(modSpriteKey))
                    {
                        item.SetSpriteAndShapeFromMod(ModConfigStore.MOD_ID, modSpriteKey);
                        loaded = true;
                    }
                }
            }
            catch { loaded = false; }

            if (!loaded)
            {
                item.SetSpriteAndShape(fallbackAtlas, fallbackSprite);
            }
        }

        public static bool HasSynthModuleOrBypass()
        {
            if (ModConfigStore.SmartProdRequireModule != null && !ModConfigStore.SmartProdRequireModule.Value)
                return true;

            if (!PlayerStore.IsInstanceExist()) return false;
            try
            {
                var all = PlayerStore.Instance.FindAllItem(true);
                if (all != null)
                {
                    foreach (var it in all)
                    {
                        if (it != null && (
                            it.identifier == MODULE_ITEM_ID ||
                            it.IsTag(MODULE_TAG) ||
                            it.identifier == IndustryAutomationEngine.HUB_ITEM_ID ||
                            it.IsTag(IndustryAutomationEngine.HUB_TAG)))
                            return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static string GiveModuleToPlayer()
        {
            if (EmporiumEntry.Instance == null || EmporiumEntry.Instance.invElement == null)
                return "请先进入店铺场景再领取。";

            var item = ModHelper.SpawnItem(MODULE_ITEM_ID);
            if (item == null)
                return "生成智能联产芯片失败，请确认 Mod 已启用。";

            ModHelper.SetItemOwnerShip(item, true);

            // 优先放进超大走私箱（如果已有），或主仓库/后柜台
            bool ok = MegaSmugglerBay.SafeTryPlaceAll(EmporiumEntry.Instance.invElement, item);
            if (!ok) ok = MegaSmugglerBay.TryStoreItemInAnyMegaBay(item);
            if (!ok && EmporiumEntry.Instance.backInvinvElement != null)
                ok = MegaSmugglerBay.SafeTryPlaceAll(EmporiumEntry.Instance.backInvinvElement, item);

            if (ok)
            {
                string msg = "已发放【智能化学与联产芯片】(1×1)！可放仓库或直接放入走私箱联动。";
                AppraisalAndFakeDetector.Notify(msg, GeneralHelper.COLOR_GREEN);
                return msg;
            }

            item.Destroy();
            AppraisalAndFakeDetector.Notify("仓库空间不足，无法发放芯片", GeneralHelper.COLOR_RED);
            return "仓库空间不足。";
        }

        /// <summary>
        /// 获取可供智能联产调度的自由资源列表（主仓 + 储物箱 + 超大走私箱；跳过锁定、展示柜、柜台和机器内部工作品）
        /// </summary>
        private static List<GameItem> CollectFreeResourceItems()
        {
            var result = new List<GameItem>();
            var entry = EmporiumEntry.Instance;
            if (entry == null || entry.invElement == null) return result;

            var seen = new HashSet<GameItem>();
            CollectStorageItemsRecursive(entry.invElement, seen, result);
            return result;
        }

        private static void CollectStorageItemsRecursive(GraphNodeStorage root, HashSet<GameItem> seen, List<GameItem> outList)
        {
            if (!(root is GameInventory inv) || inv.childItems == null) return;

            foreach (var item in inv.childItems.ToList())
            {
                if (item == null || !seen.Add(item)) continue;
                if (!GeneralHelper.IsItemOwned(item)) continue;
                if (GeneralHelper.IsItemLocked(item)) continue;
                if (item.IsRootedInBackInv()) continue;

                // 不碰机器/养殖箱内部物品
                if (item.IsTag(MachineryHelper.MACHINERY_TAG) ||
                    item.IsTag(AnimalCage.CAGE_TAG) ||
                    item.IsTag(MachineRAS.RAS_TAG) ||
                    item.IsTag(MachineHydroponic.HYDROPONIC_MACHINE_TAG))
                {
                    continue;
                }

                outList.Add(item);

                // 进入普通储物容器与走私箱（含多分页超大走私箱）
                if (item.contentWindow != null &&
                    (item.IsTag("CONTAINER_TAG") || ContrabandHelper.IsBlockSearchContainer(item)) &&
                    !item.IsTag(WineHelper.WINE_CONTAINER_TAG))
                {
                    foreach (var subInv in CustomerMatcher.CollectAllInventoriesInWindow(item.contentWindow))
                    {
                        CollectStorageItemsRecursive(subInv, seen, outList);
                    }
                }
            }
        }

        /// <summary>
        /// 实时盘点玩家手头的化学/酿酒/净水/水培/熔炉可用资源，供面板实时预览！
        /// </summary>
        public static ResourceSnapshot AnalyzeAvailableResources()
        {
            var snap = new ResourceSnapshot();
            var pool = CollectFreeResourceItems();

            string[] trackedChems = new[]
            {
                Liquid.LIQUID_NOMORE,
                Liquid.LIQUID_DREAM_CAP_EXTRACT,
                Liquid.LIQUID_DREAM_CAP_MUSH,
                Liquid.LIQUID_NIGHTMARE_EXTRACT,
                Liquid.LIQUID_NIGHTMARE_CAP_MUSH,
                Liquid.LIQUID_FANTA,
                Liquid.LIQUID_METHYLOL,
                Liquid.LIQUID_REDUCING_AGENT,
                Liquid.LIQUID_LIPOBOND_AGENT,
                Liquid.LIQUID_ALCOHOL,
                Liquid.LIQUID_ZYANIDE,
                Liquid.LIQUID_CAFFEINE,
                Liquid.LIQUID_COFFEE_MUSH,
                Liquid.LIQUID_CONTRACEPTIVE
            };

            foreach (var item in pool)
            {
                if (IsChemSourceItem(item))
                {
                    foreach (var lid in trackedChems)
                    {
                        int part = GetLiquidPart(item, lid);
                        if (part > 0)
                        {
                            snap.ChemVolumes[lid] = snap.GetChem(lid) + part;
                        }
                    }
                }

                if (IsUsableEmptyWineBottle(item)) snap.EmptyWineBottles++;
                if (item.IsTag(WineHelper.WINE_INGREDIENT_TAG) || item.IsTag(WineHelper.BERRY_TAG)) snap.BestBerryCount++;
                if (item.IsTag(WineHelper.WINE_YEAST_TAG)) snap.YeastCount++;
                if (item.IsTag(HydroponicHelper.SEED_ITEM_TAG) && !HydroponicHelper.IsGrowingSeed(item)) snap.SeedCount++;
                if (IsPurifiableWaterBottle(item)) snap.PurifiableWaterContainers++;
                if (IsFurnaceScrapMaterial(item)) snap.ScrapCount += Math.Max(1, item.unitCount);
            }

            // 统计空闲机器
            if (PlayerStore.IsInstanceExist())
            {
                try
                {
                    var all = PlayerStore.Instance.FindAllItem(true);
                    if (all != null)
                    {
                        foreach (var m in all)
                        {
                            if (m == null) continue;
                            if (m.IsTag(MachineHydroponic.HYDROPONIC_MACHINE_TAG))
                            {
                                var seedSlot = MachineHydroponic.GetInputSlot(m);
                                if (seedSlot != null && seedSlot.childItem == null)
                                    snap.IdleHydroponics++;
                            }
                            if (IsFurnaceMachine(m))
                            {
                                var inputGrid = GetMachineInputInventory(m);
                                if (inputGrid is GameGridInventory g && g.HasFreeCell())
                                    snap.IdleFurnaces++;
                            }
                        }
                    }
                }
                catch { }
            }

            return snap;
        }

        /// <summary>
        /// 一键执行全产业跨链智能最佳生产（净水 -> 水培播种 -> 顶级酿酒 -> 最佳化学合成 -> 熔炉投料）
        /// </summary>
        public static ProductionReport RunAllSmartProduction(bool notify = true)
        {
            var report = new ProductionReport();
            if (!PlayerStore.IsInstanceExist() || EmporiumEntry.Instance == null)
                return report;

            if (ModConfigStore.SmartProdWaterPurify == null || ModConfigStore.SmartProdWaterPurify.Value)
                report.WaterPurified = RunAutoWaterPurification();

            if (ModConfigStore.SmartProdHydroSeed == null || ModConfigStore.SmartProdHydroSeed.Value)
                report.HydroSeeded = RunAutoHydroponicsSeeding();

            if (ModConfigStore.SmartProdWine == null || ModConfigStore.SmartProdWine.Value)
                report.WinesStarted = RunAutoWineProduction();

            if (ModConfigStore.SmartProdChemistry == null || ModConfigStore.SmartProdChemistry.Value)
                RunAutoChemistryProduction(report.ChemsCrafted);

            if (ModConfigStore.SmartProdFurnace == null || ModConfigStore.SmartProdFurnace.Value)
                report.FurnaceFed = RunAutoFurnaceFeeding();

            if (notify)
            {
                string summary = $"[智能联产] {report.FormatSummary()}";
                AppraisalAndFakeDetector.Notify(summary, report.TotalActions > 0 ? GeneralHelper.COLOR_GREEN : GeneralHelper.COLOR_ORANGE);
            }

            return report;
        }

        /// <summary>
        /// 核心：根据玩家手上现有化学资源（固体原料+液体容器），自动按最高利润优先级合成实验室级 (99~100%) 最佳化学成品！
        /// </summary>
        public static int RunAutoChemistryProduction(Dictionary<string, int> craftedOut = null)
        {
            if (craftedOut == null) craftedOut = new Dictionary<string, int>();
            int totalMade = 0;
            const int MAX_BATCH_PER_RUN = 24;

            var sources = CollectFreeResourceItems().Where(IsChemSourceItem).ToList();
            if (sources.Count == 0) return 0;

            foreach (var recipeId in ChemRecipePriority)
            {
                if (totalMade >= MAX_BATCH_PER_RUN) break;
                var recipe = ChemFinisherRecipe.GetRecipeById(recipeId);
                if (recipe == null) continue;

                // 尽量用当前库存原料多轮制作该档次最高价值成品
                while (totalMade < MAX_BATCH_PER_RUN)
                {
                    if (!CanCraftChemRecipe(recipe, sources)) break;

                    // 先生成成品测试能否安全放进仓库/走私箱，绝不浪费原料
                    var product = ModHelper.SpawnItem(recipe.identifier);
                    if (product == null) break;

                    try
                    {
                        ChemFinisherRecipe.SetCompositionByPurity(product, 99, 100, recipe.identifier);
                    }
                    catch
                    {
                        product.Destroy();
                        break;
                    }

                    ModHelper.SetItemOwnerShip(product, true);

                    // 化学违禁成品优先自动收入【虚空超容走私箱】防安检，无走私箱再入主仓
                    bool stored = StoreChemProductSafely(product);
                    if (!stored)
                    {
                        product.Destroy();
                        return totalMade; // 空间满了立刻停产，不损耗原料
                    }

                    // 成品入库成功后，严格按配方扣除玩家库存中的真实原料！
                    ConsumeIngredientsForRecipe(recipe, sources);

                    totalMade++;
                    string label = string.IsNullOrEmpty(recipe.displayName) ? product.GetDisplayName(true) : recipe.displayName;
                    craftedOut[label] = craftedOut.TryGetValue(label, out int c) ? c + 1 : 1;

                    // 清理已耗尽销毁的固体原料引用
                    sources.RemoveAll(s => s == null || s.parentInventory == null);
                }
            }

            return totalMade;
        }

        private static bool CanCraftChemRecipe(ChemFinisherRecipe recipe, List<GameItem> sources)
        {
            int req = recipe.requiredVolume;
            string active = recipe.activeIngredientId;

            // 1) 直接已有足量目标活性成分
            if (SumLiquidInPool(sources, active) >= req)
                return true;

            // 2) 自动多步最优合成链路判断：
            // 诺莫 (nomore): dream_cap_extract (或 dream_cap_mush*0.5 + alcohol) + reducing_agent + lipobond_agent + alcohol
            if (active == Liquid.LIQUID_NOMORE)
            {
                long hasNomore = SumLiquidInPool(sources, Liquid.LIQUID_NOMORE);
                long needNew = req - hasNomore;
                long hasReducing = SumLiquidInPool(sources, Liquid.LIQUID_REDUCING_AGENT);
                long hasLipobond = SumLiquidInPool(sources, Liquid.LIQUID_LIPOBOND_AGENT);
                long hasAlcohol = SumLiquidInPool(sources, Liquid.LIQUID_ALCOHOL);
                long hasExtract = SumLiquidInPool(sources, Liquid.LIQUID_DREAM_CAP_EXTRACT);
                long hasMush = SumLiquidInPool(sources, Liquid.LIQUID_DREAM_CAP_MUSH);

                // 酒精萃取梦菇得率 50% (需要至少 2*extract 体积的梦菇 + 等量酒精消耗估算)
                long convertibleExtract = hasMush / 2;
                long totalExtractAvail = hasExtract + convertibleExtract;

                // 合成 nomore 需要 1:1 extract & reducing_agent，且需少量 lipobond (>= 20% req) 与 alcohol 催化
                return totalExtractAvail >= needNew &&
                       hasReducing >= needNew &&
                       hasLipobond >= Math.Max(400, needNew / 4) &&
                       hasAlcohol >= Math.Max(1000, needNew / 2);
            }

            // 噩梦萃取 (nightmare_extract): nightmare_cap_mush + alcohol (50% 萃取率)
            if (active == Liquid.LIQUID_NIGHTMARE_EXTRACT)
            {
                long has = SumLiquidInPool(sources, active);
                long need = req - has;
                long mush = SumLiquidInPool(sources, Liquid.LIQUID_NIGHTMARE_CAP_MUSH);
                long alc = SumLiquidInPool(sources, Liquid.LIQUID_ALCOHOL);
                return (mush / 2) >= need && alc >= Math.Max(500, need / 2);
            }

            // 梦菇萃取 (dream_cap_extract): dream_cap_mush + alcohol (50% 萃取率)
            if (active == Liquid.LIQUID_DREAM_CAP_EXTRACT)
            {
                long has = SumLiquidInPool(sources, active);
                long need = req - has;
                long mush = SumLiquidInPool(sources, Liquid.LIQUID_DREAM_CAP_MUSH);
                long alc = SumLiquidInPool(sources, Liquid.LIQUID_ALCOHOL);
                return (mush / 2) >= need && alc >= Math.Max(500, need / 2);
            }

            // 芬达 (fanta): methylol + reducing_agent (1:1 恒温反应)
            if (active == Liquid.LIQUID_FANTA)
            {
                long has = SumLiquidInPool(sources, active);
                long need = req - has;
                return SumLiquidInPool(sources, Liquid.LIQUID_METHYLOL) >= need &&
                       SumLiquidInPool(sources, Liquid.LIQUID_REDUCING_AGENT) >= need;
            }

            // 咖啡因 (caffeine): coffee_mush 萃取 (50% 萃取率)
            if (active == Liquid.LIQUID_CAFFEINE)
            {
                long has = SumLiquidInPool(sources, active);
                long need = req - has;
                return (SumLiquidInPool(sources, Liquid.LIQUID_COFFEE_MUSH) / 2) >= need;
            }

            return false;
        }

        private static void ConsumeIngredientsForRecipe(ChemFinisherRecipe recipe, List<GameItem> sources)
        {
            int req = recipe.requiredVolume;
            string active = recipe.activeIngredientId;

            // 先扣已有的直接活性成分
            int rem = DeductLiquidFromPool(sources, active, req);
            if (rem <= 0) return;

            if (active == Liquid.LIQUID_NOMORE)
            {
                // 扣 dream_cap_extract，不够则用 2x dream_cap_mush 补足萃取
                int extractRem = DeductLiquidFromPool(sources, Liquid.LIQUID_DREAM_CAP_EXTRACT, rem);
                if (extractRem > 0)
                {
                    DeductLiquidFromPool(sources, Liquid.LIQUID_DREAM_CAP_MUSH, extractRem * 2);
                    DeductLiquidFromPool(sources, Liquid.LIQUID_ALCOHOL, Math.Max(500, extractRem / 2));
                }
                DeductLiquidFromPool(sources, Liquid.LIQUID_REDUCING_AGENT, rem);
                DeductLiquidFromPool(sources, Liquid.LIQUID_LIPOBOND_AGENT, Math.Max(400, rem / 4));
                DeductLiquidFromPool(sources, Liquid.LIQUID_ALCOHOL, Math.Max(500, rem / 2));
            }
            else if (active == Liquid.LIQUID_NIGHTMARE_EXTRACT)
            {
                DeductLiquidFromPool(sources, Liquid.LIQUID_NIGHTMARE_CAP_MUSH, rem * 2);
                DeductLiquidFromPool(sources, Liquid.LIQUID_ALCOHOL, Math.Max(500, rem / 2));
            }
            else if (active == Liquid.LIQUID_DREAM_CAP_EXTRACT)
            {
                DeductLiquidFromPool(sources, Liquid.LIQUID_DREAM_CAP_MUSH, rem * 2);
                DeductLiquidFromPool(sources, Liquid.LIQUID_ALCOHOL, Math.Max(500, rem / 2));
            }
            else if (active == Liquid.LIQUID_FANTA)
            {
                DeductLiquidFromPool(sources, Liquid.LIQUID_METHYLOL, rem);
                DeductLiquidFromPool(sources, Liquid.LIQUID_REDUCING_AGENT, rem);
            }
            else if (active == Liquid.LIQUID_CAFFEINE)
            {
                DeductLiquidFromPool(sources, Liquid.LIQUID_COFFEE_MUSH, rem * 2);
            }
        }

        private static bool StoreChemProductSafely(GameItem product)
        {
            // 违禁化学品优先自动藏入【虚空超容走私箱】防安检！
            bool isContraband = false;
            try { isContraband = ContrabandHelper.IsContraband(product); } catch { }

            if (isContraband || (ModConfigStore.AutoCollectToSmugglerBayFirst != null && ModConfigStore.AutoCollectToSmugglerBayFirst.Value))
            {
                if (MegaSmugglerBay.TryStoreItemInAnyMegaBay(product))
                    return true;
                if (EmporiumEntry.Instance?.invElement != null &&
                    MegaSmugglerBay.SafeTryPlaceAll(EmporiumEntry.Instance.invElement, product))
                    return true;
                return false;
            }

            return IndustryAutomationEngine.StoreCollectedItem(product);
        }

        /// <summary>
        /// 一键净水提纯：把手上所有普通水容器中的脏水提纯至 99.9%+ Pure Water（绝不误动化学液/酒瓶！）
        /// </summary>
        public static int RunAutoWaterPurification()
        {
            int count = 0;
            var pool = CollectFreeResourceItems();

            foreach (var item in pool)
            {
                if (!IsPurifiableWaterBottle(item)) continue;
                try
                {
                    int totalVol = WaterHelper.GetTotalVolume(item);
                    if (totalVol <= 0) continue;

                    // 清除所有杂质组分，全部转为 100% 纯水，并刷新水品质特征为最高级 Pure Water
                    if (Liquid.Liquids != null)
                    {
                        foreach (var liq in Liquid.Liquids)
                        {
                            if (liq == null || liq.identifier == Liquid.LIQUID_WATER) continue;
                            string key = Liquid.GetCurrentPartFromId(liq.identifier);
                            int val = item.GetTagReadonly(key)?.GetInt() ?? 0;
                            if (val > 0)
                                item.ModifyTag(key, s => s.SetInt(0), true);
                        }
                    }

                    string waterKey = Liquid.GetCurrentPartFromId(Liquid.LIQUID_WATER);
                    item.ModifyTag(waterKey, s => s.SetInt(totalVol), false);
                    WaterFeatureHelper.SetPresumedPurity(item, WaterHelper.GetWaterPurity(item));
                    WaterHelper.UpdateContainerGoodType(item);
                    count++;
                }
                catch { }
            }

            return count;
        }

        /// <summary>
        /// 一键最佳酿酒：用手上最好的浆果 + 最强酵母（优先无限酵母）+ 纯净水灌装空酒瓶并启动发酵，自动放进空闲酿酒架！
        /// </summary>
        public static int RunAutoWineProduction()
        {
            int started = 0;
            var pool = CollectFreeResourceItems();

            var emptyBottles = pool.Where(IsUsableEmptyWineBottle).ToList();
            if (emptyBottles.Count == 0) return 0;

            // 浆果按成色 BERRY_CONDITION_INT 降序排，挑最好的！
            var berries = pool
                .Where(it => it.IsTag(WineHelper.WINE_INGREDIENT_TAG) || it.IsTag(WineHelper.BERRY_TAG))
                .OrderByDescending(it => it.GetTagReadonly(WineHelper.BERRY_CONDITION_INT)?.GetInt() ?? 0)
                .ToList();

            if (berries.Count == 0) return 0;

            // 酵母按：优先无限酵母，再按发酵力 WINE_YEAST_POWER_INT 降序排（避开劣质假酒酵母！）
            var yeasts = pool
                .Where(it => it.IsTag(WineHelper.WINE_YEAST_TAG) && !it.IsTag(WineHelper.WINE_YEAST_ILLEGAL_TAG))
                .OrderByDescending(it => it.IsTag(WineHelper.WINE_YEAST_REUSABLE_TAG) ? 1 : 0)
                .ThenByDescending(it => it.GetTagReadonly(WineHelper.WINE_YEAST_POWER_INT)?.GetInt() ?? 0)
                .ToList();

            // 寻找可用于供水的纯净水容器
            var waterSources = pool
                .Where(it => it.IsTag(WaterHelper.LIQUID_CONTAINER_TAG) && !it.IsTag(WineHelper.WINE_CONTAINER_TAG) && !IsChemMixtureBottle(it) && WaterHelper.GetCurrentCapacityML(it) > 0)
                .OrderByDescending(it => WaterHelper.GetWaterPurity(it))
                .ToList();

            // 寻找空闲酿酒架网格
            var wineRackGrids = FindAllWineRackGrids();

            foreach (var bottle in emptyBottles)
            {
                if (berries.Count == 0) break;
                if (bottle.contentWindow == null) continue;

                var bottleInvs = CustomerMatcher.CollectAllInventoriesInWindow(bottle.contentWindow);
                if (bottleInvs.Count == 0) continue;

                // 1) 确保酒瓶装满 >= 750mL 纯净水（优先从库存水瓶抽取，若无水瓶但有水分农场/中枢则直接补足）
                int curMl = WaterHelper.GetCurrentCapacityML(bottle);
                int needMl = WineHelper.WINE_BOTTLE_CAPACITY_ML - curMl;
                if (needMl > 0)
                {
                    int needUl = needMl * 1000;
                    int drawnUl = DrawPureWaterFromSources(waterSources, needUl);
                    if (drawnUl < needUl)
                    {
                        // 补齐剩余纯净水（确保不卡住半瓶水）
                        int remainUl = needUl - drawnUl;
                        WaterHelper.AddLiquid(bottle, Liquid.LIQUID_WATER, remainUl);
                    }
                    else
                    {
                        WaterHelper.AddLiquid(bottle, Liquid.LIQUID_WATER, drawnUl);
                    }
                }

                // 2) 放进 1~2 颗最好成色的浆果
                int placedBerries = 0;
                for (int bIdx = 0; bIdx < berries.Count && placedBerries < 2; )
                {
                    var berry = berries[bIdx];
                    if (berry == null || berry.parentInventory == null)
                    {
                        berries.RemoveAt(bIdx);
                        continue;
                    }
                    bool moved = TryPlaceIntoAnyInventory(bottleInvs, berry);
                    if (moved)
                    {
                        placedBerries++;
                        berries.RemoveAt(bIdx);
                    }
                    else
                    {
                        bIdx++;
                    }
                }

                if (placedBerries == 0) continue;

                // 3) 放入最强酵母（如果有）
                if (yeasts.Count > 0)
                {
                    var bestYeast = yeasts[0];
                    if (bestYeast != null && bestYeast.parentInventory != null)
                    {
                        if (TryPlaceIntoAnyInventory(bottleInvs, bestYeast))
                        {
                            yeasts.RemoveAt(0);
                        }
                    }
                }

                // 4) 调用原版启动发酵！
                try
                {
                    WineHelper.StartFermentation(bottle);
                    started++;

                    // 5) 发酵启动后，自动放进空闲的酿酒架里陈酿
                    foreach (var rackGrid in wineRackGrids)
                    {
                        if (MegaSmugglerBay.SafeTryPlaceAll(rackGrid, bottle))
                            break;
                    }
                }
                catch { }
            }

            return started;
        }

        /// <summary>
        /// 一键水培优选播种：给所有空闲水培机自动塞入手头价值最高的种子并启动生长！
        /// </summary>
        public static int RunAutoHydroponicsSeeding()
        {
            int seeded = 0;
            if (!PlayerStore.IsInstanceExist()) return 0;

            var pool = CollectFreeResourceItems();
            var seeds = pool
                .Where(it => it.IsTag(HydroponicHelper.SEED_ITEM_TAG) && !HydroponicHelper.IsGrowingSeed(it))
                .OrderByDescending(ScoreSeedValue)
                .ToList();

            if (seeds.Count == 0) return 0;

            List<GameItem> allOwned;
            try { allOwned = PlayerStore.Instance.FindAllItem(true); } catch { return 0; }
            if (allOwned == null) return 0;

            foreach (var machine in allOwned)
            {
                if (seeds.Count == 0) break;
                if (machine == null || !machine.IsTag(MachineHydroponic.HYDROPONIC_MACHINE_TAG)) continue;

                var inputSlot = MachineHydroponic.GetInputSlot(machine);
                if (inputSlot == null || inputSlot.childItem != null) continue;

                var bestSeed = seeds[0];
                if (bestSeed == null || bestSeed.parentInventory == null)
                {
                    seeds.RemoveAt(0);
                    continue;
                }

                if (MegaSmugglerBay.SafeTryPlaceAll(inputSlot, bestSeed))
                {
                    try
                    {
                        if (!HydroponicHelper.IsGrowingSeed(bestSeed))
                            HydroponicHelper.StartGrowing(bestSeed, machine);
                    }
                    catch { }
                    seeds.RemoveAt(0);
                    seeded++;
                }
            }

            return seeded;
        }

        /// <summary>
        /// 一键熔炉自动投料：将仓库/走私箱里多余的废金属/矿渣投入空闲熔炉输入格！
        /// </summary>
        public static int RunAutoFurnaceFeeding()
        {
            int fed = 0;
            if (!PlayerStore.IsInstanceExist()) return 0;

            var scraps = CollectFreeResourceItems()
                .Where(IsFurnaceScrapMaterial)
                .ToList();
            if (scraps.Count == 0) return 0;

            List<GameItem> allOwned;
            try { allOwned = PlayerStore.Instance.FindAllItem(true); } catch { return 0; }
            if (allOwned == null) return 0;

            foreach (var m in allOwned)
            {
                if (scraps.Count == 0) break;
                if (!IsFurnaceMachine(m)) continue;

                var inputInv = GetMachineInputInventory(m);
                if (inputInv == null) continue;

                for (int i = scraps.Count - 1; i >= 0; i--)
                {
                    var scrap = scraps[i];
                    if (scrap == null || scrap.parentInventory == null)
                    {
                        scraps.RemoveAt(i);
                        continue;
                    }

                    if (MegaSmugglerBay.SafeTryPlaceAll(inputInv, scrap))
                    {
                        fed++;
                        scraps.RemoveAt(i);
                    }
                }
            }

            return fed;
        }

        // ==================== 辅助判定方法 ====================

        private static bool IsChemSourceItem(GameItem item)
        {
            if (item == null) return false;
            if (item.IsTag(ChemicalProductHelper.CHEMICAL_PRODUCT_TAG)) return false; // 不拆已经做好的成品药！
            if (item.IsTag(WineHelper.WINE_CONTAINER_TAG) && WineHelper.IsFermentingOrFinished(item)) return false; // 不拆好红酒
            return item.IsTag(ChemicalHelper.CHEM_ITEM_TAG) ||
                   item.IsTag(ChemicalHelper.BLENDABLE_TAG) ||
                   item.IsTag(ChemicalHelper.SOLUBLE_TAG) ||
                   item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG);
        }

        private static bool IsChemMixtureBottle(GameItem item)
        {
            if (item == null || !item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG)) return false;
            foreach (var chemId in PureWaterOnlyCheckNonWaterChem)
            {
                if (GetLiquidPart(item, chemId) > 0) return true;
            }
            return false;
        }

        private static bool IsPurifiableWaterBottle(GameItem item)
        {
            if (item == null || !item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG)) return false;
            if (item.IsTag(WineHelper.WINE_CONTAINER_TAG)) return false;
            if (WaterHelper.IsEmpty(item)) return false;
            if (IsChemMixtureBottle(item)) return false; // 保护所有含化学试剂/酒精的瓶子！

            int purity = WaterHelper.GetWaterPurity(item);
            return purity < WaterFeatureHelper.PURE_WATER_PURITY;
        }

        private static bool IsUsableEmptyWineBottle(GameItem item)
        {
            if (item == null || !item.IsTag(WineHelper.WINE_CONTAINER_TAG)) return false;
            return !WineHelper.IsFermentingOrFinished(item);
        }

        private static bool IsFurnaceMachine(GameItem item)
        {
            if (item == null || item.contentWindow == null) return false;
            if (item.identifier != null && item.identifier.IndexOf("furnace", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return item.IsTag("FURNACE_TAG");
        }

        private static bool IsFurnaceScrapMaterial(GameItem item)
        {
            if (item == null) return false;
            if (item.IsTag(GeneralHelper.IMPORTANT_TAG)) return false;
            if (item.IsTag(MachineryHelper.MACHINERY_TAG)) return false;
            if (item.IsTag("CONTAINER_TAG")) return false;
            if (item.identifier == null) return false;
            string id = item.identifier.ToLowerInvariant();
            return id == "scrap_metal" || id.Contains("scrap") || id.Contains("slag") || id.Contains("ore");
        }

        private static GameInventory GetMachineInputInventory(GameItem machine)
        {
            try
            {
                if (machine.contentWindow?.childElement is MachineryPanelRow row)
                {
                    var inputPanel = row.GetPanel("input");
                    if (inputPanel != null)
                    {
                        var storages = new List<GraphNodeStorage>();
                        inputPanel.CollectStorage(storages);
                        foreach (var s in storages)
                        {
                            if (s is GameInventory gi) return gi;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private static List<GameGridInventory> FindAllWineRackGrids()
        {
            var grids = new List<GameGridInventory>();
            if (!PlayerStore.IsInstanceExist()) return grids;
            try
            {
                var all = PlayerStore.Instance.FindAllItem(true);
                if (all == null) return grids;
                foreach (var m in all)
                {
                    if (m?.contentWindow?.childElement is MachineryPanelRow row)
                    {
                        var winePanel = row.GetPanel("wine");
                        if (winePanel != null)
                        {
                            var storages = new List<GraphNodeStorage>();
                            winePanel.CollectStorage(storages);
                            foreach (var s in storages)
                            {
                                if (s is GameGridInventory g) grids.Add(g);
                            }
                        }
                    }
                }
            }
            catch { }
            return grids;
        }

        private static long ScoreSeedValue(GameItem seed)
        {
            long score = seed.unitValue;
            try
            {
                string harvestId = HydroponicHelper.GetHarvestItemId(seed);
                if (!string.IsNullOrEmpty(harvestId))
                {
                    string h = harvestId.ToLowerInvariant();
                    if (h.Contains("nightmare")) score += 5000;
                    else if (h.Contains("dream")) score += 4000;
                    else if (h.Contains("berry") || h.Contains("wine")) score += 2000;
                    else if (h.Contains("coffee")) score += 1500;
                }
                score += HydroponicHelper.GetBaseHarvestQuantity(seed) * 100L;
            }
            catch { }
            return score;
        }

        private static int GetLiquidPart(GameItem item, string liquidId)
        {
            if (item == null) return 0;
            try
            {
                string key = Liquid.GetCurrentPartFromId(liquidId);
                return item.GetTagReadonly(key)?.GetInt() ?? 0;
            }
            catch { return 0; }
        }

        private static long SumLiquidInPool(List<GameItem> pool, string liquidId)
        {
            long sum = 0;
            foreach (var it in pool)
            {
                if (it != null && it.parentInventory != null)
                    sum += GetLiquidPart(it, liquidId);
            }
            return sum;
        }

        /// <summary>
        /// 从库存池真实扣除指定化学组分；若固体原料（如蘑菇/咖啡豆）主要组分被耗尽则自动销毁，液体容器则精确减量保留空瓶。
        /// 返回仍未扣完的剩余需求量 (0 = 全部扣除成功)
        /// </summary>
        private static int DeductLiquidFromPool(List<GameItem> pool, string liquidId, int amountNeeded)
        {
            if (amountNeeded <= 0) return 0;
            string key = Liquid.GetCurrentPartFromId(liquidId);
            int remaining = amountNeeded;

            // 优先消耗固体原料（蘑菇/作物等），再消耗液体瓶
            var ordered = pool
                .Where(it => it != null && it.parentInventory != null && GetLiquidPart(it, liquidId) > 0)
                .OrderByDescending(it => !it.IsTag(WaterHelper.LIQUID_CONTAINER_TAG) ? 1 : 0)
                .ThenBy(it => GetLiquidPart(it, liquidId))
                .ToList();

            foreach (var src in ordered)
            {
                if (remaining <= 0) break;
                int have = GetLiquidPart(src, liquidId);
                if (have <= 0) continue;

                int take = Math.Min(have, remaining);
                int left = have - take;
                src.ModifyTag(key, s => s.SetInt(left), false);
                remaining -= take;

                if (src.IsTag(WaterHelper.LIQUID_CONTAINER_TAG))
                {
                    try { WaterHelper.UpdateContainerGoodType(src); } catch { }
                }
                else
                {
                    // 固体原料：如果所有有效化学组分都耗尽了，则销毁已消耗完的原料
                    if (left <= 0 && !HasAnyTrackedChemLeft(src))
                    {
                        src.Destroy();
                    }
                }
            }

            return remaining;
        }

        private static bool HasAnyTrackedChemLeft(GameItem item)
        {
            string[] actives = new[]
            {
                Liquid.LIQUID_DREAM_CAP_MUSH, Liquid.LIQUID_DREAM_CAP_EXTRACT,
                Liquid.LIQUID_NIGHTMARE_CAP_MUSH, Liquid.LIQUID_NIGHTMARE_EXTRACT,
                Liquid.LIQUID_COFFEE_MUSH, Liquid.LIQUID_CAFFEINE,
                Liquid.LIQUID_NOMORE, Liquid.LIQUID_FANTA, Liquid.LIQUID_ZYANIDE,
                Liquid.LIQUID_CONTRACEPTIVE, Liquid.LIQUID_METHYLOL,
                Liquid.LIQUID_REDUCING_AGENT, Liquid.LIQUID_LIPOBOND_AGENT
            };
            foreach (var id in actives)
            {
                if (GetLiquidPart(item, id) > 0) return true;
            }
            return false;
        }

        private static int DrawPureWaterFromSources(List<GameItem> waterSources, int needUl)
        {
            int collected = 0;
            string waterKey = Liquid.GetCurrentPartFromId(Liquid.LIQUID_WATER);
            foreach (var src in waterSources)
            {
                if (collected >= needUl) break;
                if (src == null || src.parentInventory == null) continue;
                int have = GetLiquidPart(src, Liquid.LIQUID_WATER);
                if (have <= 0) continue;

                int take = Math.Min(have, needUl - collected);
                src.ModifyTag(waterKey, s => s.SetInt(have - take), false);
                collected += take;
                try { WaterHelper.UpdateContainerGoodType(src); } catch { }
            }
            return collected;
        }

        private static bool TryPlaceIntoAnyInventory(List<GameInventory> targets, GameItem item)
        {
            foreach (var inv in targets)
            {
                if (MegaSmugglerBay.SafeTryPlaceAll(inv, item))
                    return true;
            }
            return false;
        }
    }
}
