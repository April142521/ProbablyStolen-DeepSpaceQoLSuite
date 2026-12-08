using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeepSpaceQoLSuite
{
    /// <summary>
    /// 全产业自动化综合道具（全产业自动化总控核心）+ 自动化维护与收集引擎：
    /// 涵盖：全店电源与电池自动满充、水培种植、水产养殖 RAS、畜牧养鼠与鼠夹、
    /// 自动喂食机、自动屠宰托盘、熔炉/打印机/培养肉/瓶子机/箱子机/化学机产出收集、
    /// 酿酒架达标收集、店面垃圾自动清理。
    /// 全部使用原版安全 API（GraphUtils.TryAcceptAll / MachineryPanel.role），
    /// 目标容器满时安全留在原机器内，绝不吞物品，且天然兼容第三方 Mod 机器！
    /// </summary>
    public static class IndustryAutomationEngine
    {
        public const string HUB_ITEM_ID = "deepspace_automation_hub";
        public const string HUB_TAG = "DEEPSPACE_AUTOMATION_HUB";
        public const string HUB_SPRITE_KEY = "omni_industry_core";

        public class AutomationStats
        {
            public int BatteriesCharged;
            public int HydroponicsWatered;
            public int RasMaintained;
            public int DispensersMaintained;
            public int FecesCleaned;
            public int CagesRepaired;
            public int OutputsCollected;
            public int WinesCollected;
            public int TrapsEmptied;
            public bool GarbageCleaned;

            public int TotalActions =>
                BatteriesCharged + HydroponicsWatered + RasMaintained +
                DispensersMaintained + FecesCleaned + CagesRepaired +
                OutputsCollected + WinesCollected + TrapsEmptied + (GarbageCleaned ? 1 : 0);

            public string FormatSummary()
            {
                var parts = new List<string>();
                if (BatteriesCharged > 0) parts.Add($"充电×{BatteriesCharged}");
                if (HydroponicsWatered > 0) parts.Add($"水培维护×{HydroponicsWatered}");
                if (RasMaintained > 0) parts.Add($"水产净水补水×{RasMaintained}");
                if (DispensersMaintained > 0) parts.Add($"喂食机维护×{DispensersMaintained}");
                if (FecesCleaned > 0) parts.Add($"清理粪便×{FecesCleaned}");
                if (CagesRepaired > 0) parts.Add($"修笼×{CagesRepaired}");
                if (OutputsCollected > 0) parts.Add($"收获/收集产出×{OutputsCollected}");
                if (WinesCollected > 0) parts.Add($"收取美酒×{WinesCollected}");
                if (TrapsEmptied > 0) parts.Add($"收鼠夹×{TrapsEmptied}");
                if (GarbageCleaned) parts.Add("店面保洁");
                return parts.Count > 0 ? string.Join("，", parts) : "一切正常，无需维护";
            }
        }

        public static void Register(ModItemDirectory directory)
        {
            if (directory == null) return;
            directory.Set(HUB_ITEM_ID, CreateAutomationHubItem);
        }

        public static GameItem CreateAutomationHubItem()
        {
            GameItem item = ItemDirectory.CreateEmptyItem(HUB_ITEM_ID);
            SmartProductionEngine.ApplyCustomOrFallbackSprite(item, HUB_SPRITE_KEY, "Items/items_tool", "storage_coordinator");
            item.name = "深空全产业中枢核心";
            item.shortDescription = "聚合全产业自动化与智能联产的终极核心道具。激活打开【深空助手总控面板】(或按 F8)；持有期间每晚自动维护供电/水培/水产/畜牧/收菜/保洁，并与【虚空超容走私箱】和【智能联产芯片】协同实现资源最优合成！";
            item.unitValue = 1500;

            item.EnableTag(HUB_TAG, false);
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

        public static bool HasAutomationHubOrBypass()
        {
            if (ModConfigStore.AutoRequireHubItem != null && !ModConfigStore.AutoRequireHubItem.Value)
                return true;

            if (!PlayerStore.IsInstanceExist()) return false;
            try
            {
                var all = PlayerStore.Instance.FindAllItem(true);
                if (all != null)
                {
                    foreach (var it in all)
                    {
                        if (it != null && (it.identifier == HUB_ITEM_ID || it.IsTag(HUB_TAG)))
                            return true;
                    }
                }
            }
            catch { }

            return false;
        }

        public static string GiveHubToPlayer()
        {
            if (EmporiumEntry.Instance == null || EmporiumEntry.Instance.invElement == null)
                return "请先进入店铺场景再领取。";

            var item = ModHelper.SpawnItem(HUB_ITEM_ID);
            if (item == null)
                return "生成自动化总控核心失败，请确认 Mod 已启用。";

            ModHelper.SetItemOwnerShip(item, true);
            bool ok = MegaSmugglerBay.SafeTryPlaceAll(EmporiumEntry.Instance.invElement, item);
            if (!ok && EmporiumEntry.Instance.backInvinvElement != null)
                ok = MegaSmugglerBay.SafeTryPlaceAll(EmporiumEntry.Instance.backInvinvElement, item);
            if (!ok && EmporiumEntry.Instance.showcaseElement != null)
                ok = MegaSmugglerBay.SafeTryPlaceAll(EmporiumEntry.Instance.showcaseElement, item);

            if (ok)
            {
                string msg = "已发放【全产业自动化总控核心】到仓库！点击激活或按 F8 打开总控面板。";
                AppraisalAndFakeDetector.Notify(msg, GeneralHelper.COLOR_GREEN);
                return msg;
            }

            item.Destroy();
            AppraisalAndFakeDetector.Notify("仓库空间不足，无法发放道具", GeneralHelper.COLOR_RED);
            return "仓库空间不足。";
        }

        /// <summary>
        /// 休眠前执行（ModHook.OnGoingSleepEarly）：确保所有产业夜间运行前电量满、水满、水净、料足、笼好！
        /// </summary>
        public static void OnGoingSleepEarly()
        {
            if (!PlayerStore.IsInstanceExist()) return;
            if (!HasAutomationHubOrBypass()) return;

            var stats = RunPreNightMaintenance();
            if (stats.TotalActions > 0)
            {
                try
                {
                    PlayerStore.Instance.AddNightLog($"[自动化总控·睡前维护] {stats.FormatSummary()}", GeneralHelper.COLOR_GREEN);
                }
                catch { }
            }
        }

        /// <summary>
        /// 醒来后执行（ModHook.OnWakingUpLate）：收集所有夜间成熟/产出的成品，清理粪便和垃圾，防堵塞！
        /// </summary>
        public static void OnWakingUpLate()
        {
            if (!PlayerStore.IsInstanceExist()) return;
            if (!HasAutomationHubOrBypass()) return;

            var stats = RunMorningCollectionAndCare();
            if (stats.TotalActions > 0)
            {
                string summary = stats.FormatSummary();
                try
                {
                    PlayerStore.Instance.AddNightLog($"[自动化总控·晨间收获] {summary}", GeneralHelper.COLOR_GREEN);
                }
                catch { }
                AppraisalAndFakeDetector.Notify($"[自动化完成] {summary}", GeneralHelper.COLOR_GREEN);
            }

            // 跨产业智能联产：若开启每日自动联产且持有联产芯片/中枢核心，自动用收获与库存资源生产最佳成品！
            if (ModConfigStore.SmartProdAutoDaily != null &&
                ModConfigStore.SmartProdAutoDaily.Value &&
                SmartProductionEngine.HasSynthModuleOrBypass())
            {
                var prod = SmartProductionEngine.RunAllSmartProduction(false);
                if (prod.TotalActions > 0)
                {
                    string pSummary = prod.FormatSummary();
                    try
                    {
                        PlayerStore.Instance.AddNightLog($"[智能联产·晨间最佳制造] {pSummary}", GeneralHelper.COLOR_GREEN);
                    }
                    catch { }
                    AppraisalAndFakeDetector.Notify($"[智能联产完成] {pSummary}", GeneralHelper.COLOR_GREEN);
                }
            }
        }

        /// <summary>
        /// 手动点击“立即执行全产业维护与收集”
        /// </summary>
        public static string RunFullCycleNow()
        {
            if (!PlayerStore.IsInstanceExist())
                return "请先进入游戏存档。";

            var pre = RunPreNightMaintenance();
            var post = RunMorningCollectionAndCare();

            var merged = new AutomationStats
            {
                BatteriesCharged = pre.BatteriesCharged + post.BatteriesCharged,
                HydroponicsWatered = pre.HydroponicsWatered + post.HydroponicsWatered,
                RasMaintained = pre.RasMaintained + post.RasMaintained,
                DispensersMaintained = pre.DispensersMaintained + post.DispensersMaintained,
                FecesCleaned = pre.FecesCleaned + post.FecesCleaned,
                CagesRepaired = pre.CagesRepaired + post.CagesRepaired,
                OutputsCollected = pre.OutputsCollected + post.OutputsCollected,
                WinesCollected = pre.WinesCollected + post.WinesCollected,
                TrapsEmptied = pre.TrapsEmptied + post.TrapsEmptied,
                GarbageCleaned = pre.GarbageCleaned || post.GarbageCleaned
            };

            string msg = $"[全产业维护完成] {merged.FormatSummary()}";
            AppraisalAndFakeDetector.Notify(msg, GeneralHelper.COLOR_GREEN);
            return msg;
        }

        public static AutomationStats RunPreNightMaintenance()
        {
            var stats = new AutomationStats();
            var allOwned = SafeFindAllOwnedItems();

            bool doPower = ModConfigStore.AutoRechargePower == null || ModConfigStore.AutoRechargePower.Value;
            bool doHydro = ModConfigStore.AutoHydroponics == null || ModConfigStore.AutoHydroponics.Value;
            bool doAqua = ModConfigStore.AutoAquaculture == null || ModConfigStore.AutoAquaculture.Value;
            bool doHusb = ModConfigStore.AutoHusbandry == null || ModConfigStore.AutoHusbandry.Value;
            bool doDisp = ModConfigStore.AutoRefillDispenserKcal == null || ModConfigStore.AutoRefillDispenserKcal.Value;

            foreach (var item in allOwned)
            {
                if (item == null) continue;

                // 1. 电池与机器满充
                if (doPower)
                {
                    if (TryFullChargeItemOrMachine(item))
                        stats.BatteriesCharged++;
                }

                // 2. 水培机自动补满纯净水（保留营养液配方，只补足水容量）
                if (doHydro && item.IsTag(MachineHydroponic.HYDROPONIC_MACHINE_TAG))
                {
                    if (MaintainHydroponicWater(item))
                        stats.HydroponicsWatered++;
                }

                // 3. 水产养殖 RAS 自动净水与补水 + 喂食机维护
                if (doAqua && item.IsTag(MachineRAS.RAS_TAG))
                {
                    if (MaintainRasTank(item))
                        stats.RasMaintained++;

                    if (doDisp)
                    {
                        var dispSlot = MachineRAS.GetDispenserSlot(item);
                        var disp = dispSlot?.childItem;
                        if (disp != null && MaintainFeedDispenser(disp))
                            stats.DispensersMaintained++;
                    }
                }

                // 4. 畜牧动物笼：清粪 + 修笼 + 喂食机维护
                if (doHusb && item.IsTag(AnimalCage.CAGE_TAG))
                {
                    stats.FecesCleaned += CleanCageFeces(item);
                    if (RepairCageIfNeeded(item))
                        stats.CagesRepaired++;

                    if (doDisp)
                    {
                        var dispSlot = AnimalCage.GetDispenserSlot(item);
                        var disp = dispSlot?.childItem;
                        if (disp != null && MaintainFeedDispenser(disp))
                            stats.DispensersMaintained++;
                    }
                }

                // 5. 独立放置的喂食机维护
                if (doDisp && item.IsTag(MachineFeedDispenser.FEED_DISPENSER_TAG))
                {
                    if (MaintainFeedDispenser(item))
                        stats.DispensersMaintained++;
                }
            }

            return stats;
        }

        public static AutomationStats RunMorningCollectionAndCare()
        {
            var stats = new AutomationStats();
            var allOwned = SafeFindAllOwnedItems();

            bool doPower = ModConfigStore.AutoRechargePower == null || ModConfigStore.AutoRechargePower.Value;
            bool doHydro = ModConfigStore.AutoHydroponics == null || ModConfigStore.AutoHydroponics.Value;
            bool doAqua = ModConfigStore.AutoAquaculture == null || ModConfigStore.AutoAquaculture.Value;
            bool doHusb = ModConfigStore.AutoHusbandry == null || ModConfigStore.AutoHusbandry.Value;
            bool doOutputs = ModConfigStore.AutoCollectOutputs == null || ModConfigStore.AutoCollectOutputs.Value;
            bool doWine = ModConfigStore.AutoCollectAgedWine != null && ModConfigStore.AutoCollectAgedWine.Value;
            bool doGarbage = ModConfigStore.AutoCleanGarbage == null || ModConfigStore.AutoCleanGarbage.Value;

            foreach (var item in allOwned)
            {
                if (item == null) continue;

                // 晨间再次顺手补满电池
                if (doPower)
                {
                    if (TryFullChargeItemOrMachine(item))
                        stats.BatteriesCharged++;
                }

                // 1. 水培收获物收集
                if (doHydro && doOutputs && item.IsTag(MachineHydroponic.HYDROPONIC_MACHINE_TAG))
                {
                    var outGrid = MachineHydroponic.GetOutputSlot(item);
                    stats.OutputsCollected += CollectAllFromInventory(outGrid);
                }

                // 2. 自动屠宰机托盘收集（包括挂在 RAS 鱼缸和动物笼上的自动屠宰机）
                if ((doAqua || doHusb) && doOutputs && item.IsTag(MachineAutoButcher.AUTO_BUTCHER_TAG))
                {
                    var outGrid = MachineAutoButcher.GetOutputGrid(item);
                    stats.OutputsCollected += CollectAllFromInventory(outGrid);
                }

                // 3. 动物笼晨间清粪 + 修笼 + 检查挂载自动屠宰机
                if (doHusb && item.IsTag(AnimalCage.CAGE_TAG))
                {
                    stats.FecesCleaned += CleanCageFeces(item);
                    if (RepairCageIfNeeded(item))
                        stats.CagesRepaired++;

                    if (doOutputs)
                    {
                        var butcher = AnimalCage.GetButcherSlot(item)?.childItem;
                        if (butcher != null)
                        {
                            stats.OutputsCollected += CollectAllFromInventory(MachineAutoButcher.GetOutputGrid(butcher));
                        }
                    }
                }

                // 4. 水产养殖 RAS 检查挂载自动屠宰机
                if (doAqua && doOutputs && item.IsTag(MachineRAS.RAS_TAG))
                {
                    var butcher = MachineRAS.GetButcherSlot(item)?.childItem;
                    if (butcher != null)
                    {
                        stats.OutputsCollected += CollectAllFromInventory(MachineAutoButcher.GetOutputGrid(butcher));
                    }
                }

                // 5. 鼠夹收鼠
                if (doHusb && item.IsTag(RatTrap.MOUSE_TRAP_TAG))
                {
                    var trapSlot = RatTrap.GetTrapSlot(item);
                    var caught = trapSlot?.childItem;
                    if (caught != null && caught.IsTag(HusbandryHelper.ANIMAL_ITEM_TAG))
                    {
                        if (StoreCollectedItem(caught))
                            stats.TrapsEmptied++;
                    }
                }

                // 6. 通用标准机器产出收集（熔炉、打印机、培养肉、瓶子机、箱子机、化学机及所有使用 role="output" 的第三方 Mod 机器！）
                if (doOutputs && item.contentWindow != null && !item.IsTag(MachineHydroponic.HYDROPONIC_MACHINE_TAG))
                {
                    stats.OutputsCollected += CollectStandardMachineOutputs(item);
                }

                // 7. 酿酒架达标成品收集
                if (doWine && item.contentWindow != null)
                {
                    stats.WinesCollected += CollectAgedWines(item);
                }
            }

            // 8. 清理店面垃圾
            if (doGarbage && PlayerStore.Instance.garbageLevel > 0)
            {
                PlayerStore.Instance.garbageLevel = 0;
                stats.GarbageCleaned = true;
            }

            return stats;
        }

        private static bool TryFullChargeItemOrMachine(GameItem item)
        {
            bool changed = false;

            // 如果是电池本身（非一次性电池）
            if (item.IsTag(PowerHelper.POWER_SOURCE_ITEM_TAG) && !PowerHelper.IsDisposablePowerSource(item))
            {
                try
                {
                    if (!PowerHelper.IsPowerSourceFull(item))
                    {
                        int maxEnergy = item.GetTagReadonly(PowerHelper.POWER_SOURCE_ITEM_MAX_ENERGY)?.GetInt() ?? 0;
                        if (maxEnergy > 0)
                        {
                            PowerHelper.SetPowerSourceAt(item, maxEnergy);
                            changed = true;
                        }
                    }
                }
                catch { }
            }

            // 如果是带电池槽的机器
            try
            {
                var batSlot = MachineHelper.GetBatterySlot(item);
                var bat = batSlot?.childItem;
                if (bat != null && bat.IsTag(PowerHelper.POWER_SOURCE_ITEM_TAG) && !PowerHelper.IsDisposablePowerSource(bat))
                {
                    if (!PowerHelper.IsPowerSourceFull(bat))
                    {
                        int maxEnergy = bat.GetTagReadonly(PowerHelper.POWER_SOURCE_ITEM_MAX_ENERGY)?.GetInt() ?? 0;
                        if (maxEnergy > 0)
                        {
                            PowerHelper.SetPowerSourceAt(bat, maxEnergy);
                            changed = true;
                        }
                    }
                }
            }
            catch { }

            return changed;
        }

        private static bool MaintainHydroponicWater(GameItem hydro)
        {
            try
            {
                var waterItem = MachineHydroponic.GetWaterSlotItem(hydro);
                if (waterItem == null || !waterItem.IsTag(WaterHelper.LIQUID_CONTAINER_TAG))
                    return false;

                int freeCap = WaterHelper.GetFreeCapacity(waterItem);
                if (freeCap > 10000) // 低于容量 10mL (10000 uL) 以上时补纯水
                {
                    WaterHelper.AddLiquid(waterItem, Liquid.LIQUID_WATER, freeCap);
                    WaterHelper.UpdateContainerGoodType(waterItem);
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static bool MaintainRasTank(GameItem ras)
        {
            try
            {
                var waterTank = MachineRAS.GetWaterSlot(ras)?.childItem;
                if (waterTank == null || !waterTank.IsTag(WaterHelper.LIQUID_CONTAINER_TAG))
                    return false;

                bool modified = false;

                // 1) 清除废料污染物（如果废料占比 > 0.5%，净化为纯净水基）
                float wastePct = AquacultureHelper.GetWastePercent(waterTank);
                if (wastePct > 0.5f)
                {
                    WaterHelper.PurifyToBaseWater(waterTank);
                    modified = true;
                }

                // 2) 补满水量（防止缺水窒息）
                int freeCap = WaterHelper.GetFreeCapacity(waterTank);
                if (freeCap > 50000) // > 50mL 缺口即补满
                {
                    WaterHelper.AddLiquid(waterTank, Liquid.LIQUID_WATER, freeCap);
                    modified = true;
                }

                if (modified)
                {
                    MachineRAS.OnWaterTankLiquidChanged(waterTank);
                    MachineRAS.UpdateSprite(ras);
                }
                return modified;
            }
            catch { }
            return false;
        }

        private static bool MaintainFeedDispenser(GameItem dispenser)
        {
            try
            {
                bool changed = false;

                // 1) 先自动粉碎玩家放进格子的食物
                var storageGrid = MachineFeedDispenser.GetStorageGrid(dispenser);
                if (storageGrid != null && storageGrid.childItems != null && storageGrid.childItems.Count > 0)
                {
                    MachineFeedDispenser.Blend(dispenser, storageGrid);
                    changed = true;
                }

                // 2) 若总热值低于 10000 kcal，补足基础安全饲料热值至 25000 kcal
                int currentKcal = dispenser.GetTagReadonly(MachineFeedDispenser.STORED_KCAL_TAG)?.GetInt() ?? 0;
                if (currentKcal < 10000)
                {
                    int add = 25000 - currentKcal;
                    dispenser.ModifyTag(MachineFeedDispenser.STORED_KCAL_TAG, s => s.SetInt(currentKcal + add), false);
                    int curOther = dispenser.GetTagReadonly(MachineFeedDispenser.STORED_OTHER_KEY)?.GetInt() ?? 0;
                    dispenser.ModifyTag(MachineFeedDispenser.STORED_OTHER_KEY, s => s.SetInt(curOther + add), false);
                    changed = true;
                }

                return changed;
            }
            catch { }
            return false;
        }

        private static int CleanCageFeces(GameItem cage)
        {
            int cleaned = 0;
            try
            {
                var grid = AnimalCage.GetCageInventory(cage);
                if (grid == null || grid.childItems == null) return 0;

                var toRemove = new List<GameItem>();
                foreach (var it in grid.childItems)
                {
                    if (it != null && it.IsTag(HusbandryHelper.ANIMAL_FECES_TAG))
                        toRemove.Add(it);
                }

                foreach (var feces in toRemove)
                {
                    feces.Destroy();
                    cleaned++;
                }
            }
            catch { }
            return cleaned;
        }

        private static bool RepairCageIfNeeded(GameItem cage)
        {
            try
            {
                int hp = cage.GetTagReadonly(AnimalCage.CAGE_HEALTH_TAG)?.GetInt() ?? AnimalCage.MAX_HEALTH;
                int maxHp = cage.GetTagReadonly(AnimalCage.CAGE_MAX_HEALTH_TAG)?.GetInt() ?? AnimalCage.MAX_HEALTH;
                if (maxHp > 0 && hp < maxHp)
                {
                    cage.ModifyTag(AnimalCage.CAGE_HEALTH_TAG, s => s.SetInt(maxHp), false);
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static int CollectStandardMachineOutputs(GameItem machine)
        {
            int count = 0;
            try
            {
                if (machine.contentWindow?.childElement is MachineryPanelRow row)
                {
                    var outputPanel = row.GetPanel("output");
                    if (outputPanel != null)
                    {
                        var invs = new List<GameInventory>();
                        CollectInventoriesFromPanel(outputPanel, invs);
                        foreach (var inv in invs)
                        {
                            count += CollectAllFromInventory(inv);
                        }
                    }
                }
            }
            catch { }
            return count;
        }

        private static int CollectAgedWines(GameItem machine)
        {
            int count = 0;
            int minScore = ModConfigStore.AutoWineMinAgeDays != null ? ModConfigStore.AutoWineMinAgeDays.Value : 80;
            try
            {
                if (machine.contentWindow?.childElement is MachineryPanelRow row)
                {
                    var winePanel = row.GetPanel("wine");
                    if (winePanel != null)
                    {
                        var invs = new List<GameInventory>();
                        CollectInventoriesFromPanel(winePanel, invs);
                        foreach (var inv in invs)
                        {
                            if (inv?.childItems == null) continue;
                            var snapshot = inv.childItems.ToList();
                            foreach (var wine in snapshot)
                            {
                                if (wine == null) continue;
                                if (!WineHelper.IsFinishedWine(wine)) continue;
                                int score = wine.GetTagReadonly(WineHelper.WINE_SCORE_INT)?.GetInt() ?? 0;
                                if (score >= minScore)
                                {
                                    if (StoreCollectedItem(wine))
                                        count++;
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return count;
        }

        private static void CollectInventoriesFromPanel(MachineryPanel panel, List<GameInventory> outList)
        {
            if (panel == null) return;
            var storages = new List<GraphNodeStorage>();
            panel.CollectStorage(storages);
            foreach (var s in storages)
            {
                if (s is GameInventory gi && !outList.Contains(gi))
                    outList.Add(gi);
            }
        }

        private static int CollectAllFromInventory(GameInventory inv)
        {
            if (inv == null || inv.childItems == null || inv.childItems.Count == 0)
                return 0;

            int moved = 0;
            var snapshot = inv.childItems.ToList();
            foreach (var it in snapshot)
            {
                if (it == null) continue;
                if (GeneralHelper.IsItemLocked(it)) continue;
                if (it.IsTag(MachineHelper.MANUAL_TAG)) continue;
                if (StoreCollectedItem(it))
                    moved++;
            }
            return moved;
        }

        /// <summary>
        /// 安全收纳产出物品：根据玩家设置优先放入主仓库或超大走私箱；两者皆满时留在原位绝不吞物品！
        /// </summary>
        public static bool StoreCollectedItem(GameItem item)
        {
            if (item == null || EmporiumEntry.Instance == null) return false;
            ModHelper.SetItemOwnerShip(item, true);

            bool smugglerFirst = ModConfigStore.AutoCollectToSmugglerBayFirst != null &&
                                 ModConfigStore.AutoCollectToSmugglerBayFirst.Value;

            if (smugglerFirst)
            {
                if (MegaSmugglerBay.TryStoreItemInAnyMegaBay(item))
                    return true;
                if (EmporiumEntry.Instance.invElement != null &&
                    MegaSmugglerBay.SafeTryPlaceAll(EmporiumEntry.Instance.invElement, item))
                    return true;
            }
            else
            {
                if (EmporiumEntry.Instance.invElement != null &&
                    MegaSmugglerBay.SafeTryPlaceAll(EmporiumEntry.Instance.invElement, item))
                    return true;
                if (MegaSmugglerBay.TryStoreItemInAnyMegaBay(item))
                    return true;
            }

            return false;
        }

        private static List<GameItem> SafeFindAllOwnedItems()
        {
            try
            {
                var list = PlayerStore.Instance.FindAllItem(true);
                return list != null ? new List<GameItem>(list) : new List<GameItem>();
            }
            catch
            {
                return new List<GameItem>();
            }
        }
    }
}
