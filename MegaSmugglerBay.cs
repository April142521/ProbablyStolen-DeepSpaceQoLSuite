using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceQoLSuite
{
    /// <summary>
    /// 超大容量多标签页防安检走私箱：
    /// - 采用原版 smuggler_bay 容器标识 + ITEM_HIDDEN_TAG，100% 原生免疫安检搜查
    /// - 采用原版 MachineryTabs 多分页，每页默认 12x9，默认 6 页（648格），兼顾超大空间与窗口舒适度
    /// - 支持原版存档序列化，绝不破坏存档
    /// </summary>
    public static class MegaSmugglerBay
    {
        public const string ITEM_ID = "deepspace_mega_smuggler_bay";
        public const string MEGA_SMUGGLER_TAG = "DEEPSPACE_MEGA_SMUGGLER_BAY";
        public const string CUSTOM_SPRITE_KEY = "void_smuggler_vault";

        public static void Register(ModItemDirectory directory)
        {
            if (directory == null) return;
            directory.Set(ITEM_ID, CreateMegaSmugglerBay);
        }

        public static GameItem CreateMegaSmugglerBay()
        {
            int tabCount = ModConfigStore.MegaSmugglerTabCount != null
                ? Mathf.Clamp(ModConfigStore.MegaSmugglerTabCount.Value, 2, 8)
                : 6;
            int width = ModConfigStore.MegaSmugglerWidth != null
                ? Mathf.Clamp(ModConfigStore.MegaSmugglerWidth.Value, 8, 16)
                : 12;
            int height = ModConfigStore.MegaSmugglerHeight != null
                ? Mathf.Clamp(ModConfigStore.MegaSmugglerHeight.Value, 6, 12)
                : 9;

            var tabs = new MachineryTabs();
            var grids = new List<GameGridInventory>();

            for (int i = 0; i < tabCount; i++)
            {
                var grid = new GameGridInventory(width, height).SetMachineryStyle();
                grid.identifier = "smuggler_bay"; // 关键：让 GameItem.IsRootedInSmugglerBay() 原生识别！
                grids.Add(grid);
                tabs.AddTab($"暗舱 {i + 1}", MachineHelper.WrapInIntake(grid, true));
            }

            var panel = MachineHelper.Panel("虚空走私暗舱", tabs, "storage", true);
            var window = MachineHelper.CreateMachineryWindow(true, new[] { panel });
            window.SetTitle("虚空超容走私箱 [安检隐身]");

            GameItem item = ItemDirectory.CreateEmptyItem(ITEM_ID);
            item.SetContentWindow(window);
            SmartProductionEngine.ApplyCustomOrFallbackSprite(item, CUSTOM_SPRITE_KEY, "Items/items_ship", "smuggler_bay");
            item.name = "虚空超容走私箱";
            item.shortDescription = $"拥有 {tabCount} 个独立暗舱（每舱 {width}×{height}，总计 {tabCount * width * height} 格）的高级走私暗舱，内部违禁品与赃物 100% 免疫安检搜查；可与【深空全产业中枢核心】和【智能化学联产芯片】共享原料与成品！";
            item.unitValue = 1200;

            item.EnableTag("CONTAINER_TAG", false);
            item.EnableTag(ContrabandHelper.ITEM_HIDDEN_TAG, false);
            item.EnableTag(GeneralHelper.IMPORTANT_TAG, false);
            item.EnableTag(MEGA_SMUGGLER_TAG, false);
            item.EnableTag("SYSTEM_TAG", false);
            item.EnableTag("SYSTEM_TAG_UTILITY", false);
            item.SetGameItemType("STORAGE");

            // 为每一页都初始化原版走私箱规则（防止走私箱套娃导致递归异常）
            foreach (var grid in grids)
            {
                ContainerHelper.InitSmugglerBay(grid, item);
            }

            ModHelper.SetSource(item, ModConfigStore.MOD_ID, ModConfigStore.MOD_NAME);
            return item;
        }

        /// <summary>
        /// 获取玩家拥有的所有超大走私箱
        /// </summary>
        public static List<GameItem> FindAllOwnedMegaBays()
        {
            var result = new List<GameItem>();
            if (!PlayerStore.IsInstanceExist()) return result;

            try
            {
                var all = PlayerStore.Instance.FindAllItem(true);
                if (all != null)
                {
                    foreach (var it in all)
                    {
                        if (it != null && (it.identifier == ITEM_ID || it.IsTag(MEGA_SMUGGLER_TAG)))
                            result.Add(it);
                    }
                }
            }
            catch { }

            return result;
        }

        /// <summary>
        /// 获取超大走私箱里的所有分页网格
        /// </summary>
        public static List<GameGridInventory> GetAllTabGrids(GameItem megaBay)
        {
            var grids = new List<GameGridInventory>();
            if (megaBay == null || megaBay.contentWindow == null) return grids;

            foreach (var inv in CustomerMatcher.CollectAllInventoriesInWindow(megaBay.contentWindow))
            {
                if (inv is GameGridInventory g)
                    grids.Add(g);
            }
            return grids;
        }

        /// <summary>
        /// 安全转移物品工具：
        /// 注意原版 GraphUtils.TryAcceptAll 返回的是“剩余未放进去的数量 (remaining = amount - accepted)”，
        /// 返回 0（或小于初始数量）才是放入成功！
        /// </summary>
        public static bool SafeTryPlaceAll(GraphNodeStorage target, GameItem item)
        {
            if (target == null || item == null) return false;
            int beforeCount = item.unitCount;
            if (beforeCount <= 0) return false;
            var beforeInv = item.parentInventory;

            int remaining = GraphUtils.TryAcceptAll(target, item, -1);
            if (remaining < beforeCount) return true;
            if (item.parentInventory != null && item.parentInventory != beforeInv) return true;
            return false;
        }

        /// <summary>
        /// 尝试将某件物品存入任意一个超大走私箱的空闲分页中
        /// </summary>
        public static bool TryStoreItemInAnyMegaBay(GameItem item)
        {
            if (item == null) return false;
            if (ContrabandHelper.IsBlockSearchContainer(item)) return false;

            var bays = FindAllOwnedMegaBays();
            foreach (var bay in bays)
            {
                if (bay == item) continue;
                foreach (var grid in GetAllTabGrids(bay))
                {
                    if (SafeTryPlaceAll(grid, item))
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 在主仓库生成一个超大走私箱供玩家使用
        /// </summary>
        public static string GiveToPlayer()
        {
            if (EmporiumEntry.Instance == null || EmporiumEntry.Instance.invElement == null)
                return "请先进入店铺场景再领取。";

            var item = ModHelper.SpawnItem(ITEM_ID);
            if (item == null)
                return "生成超大走私箱失败，请确认 Mod 已正确启用。";

            ModHelper.SetItemOwnerShip(item, true);

            bool ok = SafeTryPlaceAll(EmporiumEntry.Instance.invElement, item);
            if (!ok && EmporiumEntry.Instance.backInvinvElement != null)
                ok = SafeTryPlaceAll(EmporiumEntry.Instance.backInvinvElement, item);
            if (!ok && EmporiumEntry.Instance.showcaseElement != null)
                ok = SafeTryPlaceAll(EmporiumEntry.Instance.showcaseElement, item);

            if (ok)
            {
                string msg = "已发放【虚空超容走私箱】到仓库！";
                AppraisalAndFakeDetector.Notify(msg, GeneralHelper.COLOR_GREEN);
                return msg;
            }

            item.Destroy();
            AppraisalAndFakeDetector.Notify("仓库与柜台空间不足，请先腾出空位", GeneralHelper.COLOR_RED);
            return "仓库空间不足。";
        }
    }
}
