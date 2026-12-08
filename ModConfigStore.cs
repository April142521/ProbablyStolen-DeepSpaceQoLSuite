using System;

namespace DeepSpaceQoLSuite
{
    public static class ModConfigStore
    {
        public const string MOD_ID = "april.deepspace.qol_suite";
        public const string MOD_NAME = "深空当铺全能本地助手";

        public static ModConfig Config { get; private set; }

        // 鉴定模块
        public static ConfigEntry<bool> ShowAppraisalTooltip;
        public static ConfigEntry<bool> ShowFakeTooltip;
        public static ConfigEntry<bool> AutoSubmitAppraisal;

        // 改造人识别模块
        public static ConfigEntry<bool> AutoScanAugOnArrival;
        public static ConfigEntry<bool> AutoScanAugPlaySound;
        public static ConfigEntry<bool> AugDetectShowWanted;

        // 客户选货模块
        public static ConfigEntry<bool> MatcherIncludeSmugglerBay;
        public static ConfigEntry<bool> MatcherIncludeDisplayCase;
        public static ConfigEntry<bool> MatcherSkipImportantItems;
        public static ConfigEntry<bool> MatcherRespectBudget;

        // 超大走私箱模块
        public static ConfigEntry<int> MegaSmugglerTabCount;
        public static ConfigEntry<int> MegaSmugglerWidth;
        public static ConfigEntry<int> MegaSmugglerHeight;

        // 全产业自动化模块
        public static ConfigEntry<bool> AutoRequireHubItem;
        public static ConfigEntry<bool> AutoRechargePower;
        public static ConfigEntry<bool> AutoHydroponics;
        public static ConfigEntry<bool> AutoAquaculture;
        public static ConfigEntry<bool> AutoHusbandry;
        public static ConfigEntry<bool> AutoCollectOutputs;
        public static ConfigEntry<bool> AutoCollectAgedWine;
        public static ConfigEntry<int> AutoWineMinAgeDays;
        public static ConfigEntry<bool> AutoCleanGarbage;
        public static ConfigEntry<bool> AutoCollectToSmugglerBayFirst;
        public static ConfigEntry<bool> AutoRefillDispenserKcal;

        // 一键整理模块
        public static ConfigEntry<bool> SortMergeStacksFirst;
        public static ConfigEntry<bool> SortBigItemsFirst;
        public static ConfigEntry<bool> SortFromEnd;

        // 智能资源最佳联产模块
        public static ConfigEntry<bool> SmartProdRequireModule;
        public static ConfigEntry<bool> SmartProdAutoDaily;
        public static ConfigEntry<bool> SmartProdChemistry;
        public static ConfigEntry<bool> SmartProdWine;
        public static ConfigEntry<bool> SmartProdWaterPurify;
        public static ConfigEntry<bool> SmartProdHydroSeed;
        public static ConfigEntry<bool> SmartProdFurnace;

        // 拾荒最优打包模块
        public static ConfigEntry<bool> ScavAllowSwapWithBackpack;
        public static ConfigEntry<bool> ScavUsePockets;
        public static ConfigEntry<bool> ScavProtectCarriedTools;

        public static void Init()
        {
            Config = ModConfig.For(MOD_ID);

            ShowAppraisalTooltip = Config.Define(
                "show_appraisal_tooltip", true, "鉴定助手",
                () => "悬浮显示鉴定品真实估值",
                () => "在物品提示框中直接显示鉴定品的精确基准价值（兼容其他Mod的鉴定品）。",
                false);

            ShowFakeTooltip = Config.Define(
                "show_fake_tooltip", true, "鉴定助手",
                () => "悬浮显示真假与虚标信息",
                () => "在物品提示框中显示香烟/粮票/注射器真伪、虚标属性、弹药箱缺量及假酒提示。",
                false);

            AutoSubmitAppraisal = Config.Define(
                "auto_submit_appraisal", false, "鉴定助手",
                () => "一键鉴定时直接提交估价",
                () => "开启后在鉴定界面按一键鉴定会直接提交准确估价；关闭则只自动填入输入框供你确认。",
                false);

            AutoScanAugOnArrival = Config.Define(
                "auto_scan_aug_arrival", false, "改造人识别",
                () => "顾客进店自动识别改造人",
                () => "开启后每当新顾客抵达柜台，自动完成改造人扫描并弹窗提示（不消耗扫描仪电量）。关闭则仅按 F5 或点按钮手动识别。",
                false);

            AutoScanAugPlaySound = Config.Define(
                "auto_scan_aug_sound", true, "改造人识别",
                () => "识别改造人时播放扫描/警报音效",
                () => "检出改造人时播放警报提示音，正常人类播放声呐确认音。",
                false);

            AugDetectShowWanted = Config.Define(
                "aug_detect_show_wanted", true, "改造人识别",
                () => "扫描时顺带提示通缉犯（含隐蔽通缉）",
                () => "识别改造人时，如果对方同时是通缉犯，一并提示其真名与举报赏金。",
                false);

            MatcherIncludeSmugglerBay = Config.Define(
                "matcher_include_smuggler", true, "客户选货",
                () => "选货时包含走私箱内商品",
                () => "按客户需求挑选商品时，同时检索普通走私箱与超大走私箱里的己方物品。",
                false);

            MatcherIncludeDisplayCase = Config.Define(
                "matcher_include_showcase", false, "客户选货",
                () => "选货时包含展示柜内商品",
                () => "开启后会把展示柜中的商品也纳入客户选货候选池。",
                false);

            MatcherSkipImportantItems = Config.Define(
                "matcher_skip_important", true, "客户选货",
                () => "跳过重要物品与机器工具",
                () => "避免自动把带有重要标签的道具、机器或容器搬到售卖台。",
                false);

            MatcherRespectBudget = Config.Define(
                "matcher_respect_budget", true, "客户选货",
                () => "一键配货严格贴合客户预算",
                () => "优先挑选总价不超过客户剩余预算且收益最高的组合。",
                false);

            MegaSmugglerTabCount = Config.Define(
                "mega_smuggler_tabs", 6, "超大走私箱",
                () => "走私箱标签页数量 (新建生效)",
                2, 8,
                () => "新生成的超大容量走私箱拥有的独立分页数（默认6页）。",
                false);

            MegaSmugglerWidth = Config.Define(
                "mega_smuggler_width", 12, "超大走私箱",
                () => "走私箱单页宽度 (新建生效)",
                8, 16,
                () => "每页网格列数（默认12列，兼顾大容量与屏幕舒适度）。",
                false);

            MegaSmugglerHeight = Config.Define(
                "mega_smuggler_height", 9, "超大走私箱",
                () => "走私箱单页高度 (新建生效)",
                6, 12,
                () => "每页网格行数（默认9行，6页共648格）。",
                false);

            AutoRequireHubItem = Config.Define(
                "auto_require_hub", true, "全产业自动化",
                () => "需要拥有自动化总控核心道具才自动运行",
                () => "开启后只要主仓/走私箱/柜台拥有【全产业自动化总控核心】就会每晚自动运行；关闭则全局常驻。",
                false);

            AutoRechargePower = Config.Define(
                "auto_recharge_power", true, "全产业自动化",
                () => "自动满充全店机器与电池",
                () => "每晚休眠前自动为所有机器电池槽及可充电电池充满电量。",
                false);

            AutoHydroponics = Config.Define(
                "auto_hydroponics", true, "全产业自动化",
                () => "水培种植自动化 (补水/维持/收菜)",
                () => "自动给水培机水箱补满纯水并收获输出格成熟作物。",
                false);

            AutoAquaculture = Config.Define(
                "auto_aquaculture", true, "全产业自动化",
                () => "水产养殖自动化 (净水/补水/收鱼)",
                () => "自动维持RAS水产箱水量与净水，并收集自动屠宰托盘产出。",
                false);

            AutoHusbandry = Config.Define(
                "auto_husbandry", true, "全产业自动化",
                () => "畜牧养鼠自动化 (清粪/修笼/收鼠)",
                () => "自动清理笼内粪便、修复笼子耐久、收集屠宰产出与鼠夹捕获。",
                false);

            AutoRefillDispenserKcal = Config.Define(
                "auto_refill_dispenser", true, "全产业自动化",
                () => "喂食机自动粉碎与补足饲料",
                () => "自动粉碎喂食机内投入的食物；当热值过低时自动补充基础饲料防止饿死。",
                false);

            AutoCollectOutputs = Config.Define(
                "auto_collect_outputs", true, "全产业自动化",
                () => "自动收集各产业机器产出",
                () => "早晨自动把水培、培养肉、熔炉、打印机、瓶子打印机、箱子机、化学机等输出格产物收纳进库。",
                false);

            AutoCollectAgedWine = Config.Define(
                "auto_collect_wine", false, "全产业自动化",
                () => "自动收取达标陈酿美酒",
                () => "当酿酒架里的成品酒分数/陈酿达标时自动收纳。",
                false);

            AutoWineMinAgeDays = Config.Define(
                "auto_wine_min_score", 80, "全产业自动化",
                () => "自动收酒最低品质评分",
                10, 200,
                () => "酿酒架中的成品酒评分达到此值时自动收纳（默认80）。",
                false);

            AutoCleanGarbage = Config.Define(
                "auto_clean_garbage", true, "全产业自动化",
                () => "自动清理店面垃圾",
                () => "每天自动清除店内垃圾值，维持高店铺吸引力。",
                false);

            AutoCollectToSmugglerBayFirst = Config.Define(
                "auto_collect_to_smuggler", false, "全产业自动化",
                () => "产出优先收纳进超大走私箱",
                () => "开启后优先收入超大走私箱，满格再入主仓库；关闭则优先入主仓库，满格再入超大走私箱。",
                false);

            SortMergeStacksFirst = Config.Define(
                "sort_merge_stacks", true, "一键整理",
                () => "整理前先合并同类堆叠",
                () => "安全合并同一容器内允许堆叠的同类物品，进一步节省空间。",
                false);

            SortBigItemsFirst = Config.Define(
                "sort_big_first", true, "一键整理",
                () => "优先摆放大型物品",
                () => "从大件到小件紧凑排列，最大化利用网格空间。",
                false);

            SortFromEnd = Config.Define(
                "sort_from_end", false, "一键整理",
                () => "从容器末尾开始排列",
                () => "勾选后物品靠容器底部/末尾聚集，默认靠左上角聚集。",
                false);

            SmartProdRequireModule = Config.Define(
                "smart_prod_require_module", true, "智能资源联产",
                () => "需要持有【联产芯片】或【中枢核心】才自动联产",
                () => "开启后只要仓库或走私箱内拥有【智能化学与联产芯片】或【深空全产业中枢核心】即可自动执行。",
                false);

            SmartProdAutoDaily = Config.Define(
                "smart_prod_auto_daily", true, "智能资源联产",
                () => "每天早晨收菜后自动执行智能联产",
                () => "自动用仓库与走私箱中现有原料进行净水提纯、优选播种、顶级酿酒、最优化学合成与熔炉投料。",
                false);

            SmartProdChemistry = Config.Define(
                "smart_prod_chemistry", true, "智能资源联产",
                () => "🧪 自动合成最高价值实验室级化学品",
                () => "严格消耗手头梦菇/噩梦菇/酒精/还原剂/脂键剂/甲醇/咖啡豆等，按最高价值优先级做出 99~100% 纯度成品并优先藏入走私箱。",
                false);

            SmartProdWine = Config.Define(
                "smart_prod_wine", true, "智能资源联产",
                () => "🍷 自动使用最好浆果+最强酵母酿酒入架",
                () => "自动挑选最高成色浆果与最强酵母，灌满纯净水启动发酵并放入空闲酿酒架陈酿。",
                false);

            SmartProdWaterPurify = Config.Define(
                "smart_prod_water", true, "智能资源联产",
                () => "💧 自动提纯普通水瓶至最高纯净水 (99.9%+)",
                () => "仅提纯普通饮用水瓶，自动跳过含化学药液/酒类的容器。",
                false);

            SmartProdHydroSeed = Config.Define(
                "smart_prod_hydro_seed", true, "智能资源联产",
                () => "🌱 自动给空闲水培机播种最高价值种子",
                () => "优先种梦菇/噩梦菇/浆果等高价值作物，反哺化学与酿酒产线。",
                false);

            SmartProdFurnace = Config.Define(
                "smart_prod_furnace", true, "智能资源联产",
                () => "🔥 自动将多余废金属/矿渣投入空闲熔炉",
                () => "将仓库与走私箱中低价废金属自动填入空闲熔炉，绝不误吞贵重物品。",
                false);

            ScavAllowSwapWithBackpack = Config.Define(
                "scav_allow_swap", true, "拾荒最优打包",
                () => "允许用地上高价品置换包内低价战利品",
                () => "开启后会综合背包内普通战利品与地面物品计算全局最大总价，自动把便宜货放回地面、装入更值钱的物品；关闭则只往当前空位填。",
                false);

            ScavUsePockets = Config.Define(
                "scav_use_pockets", true, "拾荒最优打包",
                () => "联动左右口袋一起优化最大价值",
                () => "优先将体积大、单价高的物品塞进左右口袋，腾出背包网格塞入更多高密度高价物品。",
                false);

            ScavProtectCarriedTools = Config.Define(
                "scav_protect_tools", true, "拾荒最优打包",
                () => "保护随身携带的工具/扫描仪/容器",
                () => "绝不会把带出门的拾荒扫描仪、撬棍、手电、钥匙、重要物品或锁定物品丢到地上。",
                false);
        }
    }
}
