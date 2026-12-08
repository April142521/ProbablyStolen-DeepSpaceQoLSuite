# 深空当铺全能助手 | DeepSpace QoL & Omni-Automation Suite

<p align="center">
  <img src="preview.png" alt="DeepSpace QoL Suite Cover" width="320" />
</p>

> **Steam 创意工坊 / Steam Workshop**：[https://steamcommunity.com/sharedfiles/filedetails/?id=3852818544](https://steamcommunity.com/sharedfiles/filedetails/?id=3852818544)
>
> **适配游戏**：《深空当铺：可能是偷的》(*Probably Stolen*) `v0.46D`
> **Mod ID**：`april.deepspace.qol_suite` ｜ **作者**：四月是谁不重要
> **官方安全扫描权限**：**无 (`<Capabilities />`)** — 零文件读写、零网络、零进程、零外部反射、零侵入式 Harmony 补丁

---

## ⚠️ 定位说明
本 Mod 定位为 **超模 / 后期减负养老 / 爽玩向全能辅助**，所有子功能均可在游戏主菜单 **Mod 设置** 或游戏内按 **`F8` 总控面板** 独立开关，且完全开源供玩家审查源码，确保纯净零毒。

---

## ⌨️ 快捷键速查

| 快捷键 | 功能 | 说明 |
| :---: | :--- | :--- |
| **`F5`** | **一键识别改造人 (Aug)** | 瞬间同步原版扫描状态，显示伪装等级 (`T1~T4`)、动作破绽与站内渗透度；顺带提示普通/隐蔽通缉犯；可选“顾客进店自动识别” |
| **`F6`** | **一键鉴定真假 & 精准估值** | Tooltip 直显鉴定品精确基准值（兼容第三方 Mod 鉴定品）、香烟/粮票/注射器异常点、真实水纯度%、假重/假耐久/假锭纯度/弹药箱缺量/假酒；按 `F6` 自动填值或揭穿虚标 |
| **`F7`** | **智能选货 / 拾荒打包（自适应）** | **在店里**：按客户需求、预算与多样性一键配货上台（支持普通买客与枪械订单）；**外出拾荒**：一键执行 2D 网格+口袋最大价值打包 |
| **`F8`** | **打开 / 关闭全能总控面板** | 基于游戏原生 `CustomUIManager` 构建的 6 标签页控制中心，可免费领取三件专属像素道具并实时配置所有功能 |
| **`F9`** | **增强型一键整理** | 先安全合并同类可堆叠物品，再调用原版整理保留锚定保护与撤销；自动跳过模块舱、动物笼与水产箱 |
| **`F10`** | **全产业跨链智能最佳联产** | 严格消耗手头真实原料：净水提纯 (`99.9%+`) → 水培优选播种 → 顶级酿酒入架 → 多步合成 `99~100%` 实验室级化学品 → 空闲熔炉投料 |
| **`F11`** | **拾荒一键打包最大价值** | 专属拾荒打包热键（2D 网格多策略装箱 + 左右口袋协同优化，自动保护随身工具与扫描仪） |

---

## 🎨 原创像素艺术三件套（互相搭配联动）

进入存档后按 **`F8` → 快捷操作** 即可免费领取（均为严格对齐游戏 `16px/格` 网格的原创像素图）：

| 图标 | 道具名 | 占格 | 作用与联动 |
| :---: | :--- | :---: | :--- |
| <img src="Textures/Items/void_smuggler_vault.png" width="48" /> | **虚空超容走私箱** | `2×2` | 原版 `MachineryTabs` 多页防安检暗舱（默认 6 页 × 12×9 = 648 格，可配至 1120 格），100% 免疫安检；自动作为全产业共享原料库与违禁成品隐身库 |
| <img src="Textures/Items/omni_industry_core.png" width="48" /> | **深空全产业中枢核心** | `2×2` | 激活打开总控面板；持有期间每晚自动满充供电、水培补水收菜、RAS 水产净水补水、动物笼清粪修笼、喂食机维护、全机器产出收集与店面保洁 |
| <img src="Textures/Items/chem_synth_module.png" width="32" /> | **智能化学与联产芯片** | `1×1` | 可放仓库或直接插进走私箱联动；每天早晨收菜后（或按 `F10`）自动根据手头原料合成最高品质化学品/红酒/纯水并自动播种、投料 |

---

## 🛡️ 安全与兼容性架构
- **零权限声明**：`manifest.xml` 中 `<Capabilities />` 为空，通过游戏内置 `ModScanner` 全部检测（`0 Findings`、`0 HardFlags`）。
- **无侵入设计**：全程使用官方 `ModHook`、`ModConfig`、`CustomUIManager` 与原版核心 Helper API，未打入侵入性 Harmony Patch。
- **跨 Mod 兼容**：
  - 鉴定估值通过 `AppraisalItemRegistry` / `AppraisalHelper.GetCorrectBaseValue` 自动兼容第三方 Mod 新增鉴定品；
  - 客户选货通过 `StoreClient.IsClientBuyingThisItem` 自动兼容第三方 Mod 客户与商品；
  - 机器产出收集基于 `MachineryPanel.role == "output"` 自动兼容第三方 Mod 标准机器。
- **零吞物保障**：所有收菜、联产与拾荒转移均在仓库/目标容器满时立即安全停手，绝不销毁原料或物品。

---

## 🛠️ 本地自行编译 (Build from Source)

本项目完全开源，任何玩家都可以直接审查源码并自行编译：

1. 安装正版 Steam 游戏 *Probably Stolen*；
2. 拥有 Windows 自带的 `.NET Framework 4.x` (`csc.exe`) 或 Visual Studio / MSBuild 的 Roslyn `csc.exe`；
3. 在项目根目录运行：
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1
   ```
   （脚本会自动查找常见 Steam 库路径，也可以手动传入游戏目录：`.\build.ps1 -GameDir "C:\Program Files (x86)\Steam\steamapps\common\Probably Stolen"`）
4. 脚本会自动将编译好的 `DeepSpaceQoLSuite.dll`、`manifest.xml`、`preview.png` 与 `Textures/` 部署到游戏 `Mods\DeepSpaceQoLSuite\` 目录。

---

## 📁 源码结构

- `DeepSpaceQoLMod.cs` — `IMod` 入口、官方 `ModHook` 生命周期与快捷键监听
- `ModConfigStore.cs` — 基于官方 `ModConfig` 的全部可开关配置项
- `AugDetector.cs` — 一键识别改造人 (Aug) 与通缉犯检测（含进店自动识别）
- `AppraisalAndFakeDetector.cs` — Tooltip 透视、真假验真与鉴定品精确估值
- `CustomerMatcher.cs` — 客户需求分析、枪械订单校验与一键配货
- `ScavengeOptimizer.cs` — 2D 网格多策略装箱 + 口袋协同拾荒最大价值求解器
- `MegaSmugglerBay.cs` — 超大容量多分页防安检走私箱 (`smuggler_bay` 原生兼容)
- `IndustryAutomationEngine.cs` — 全产业夜间维护与产出收集引擎 + 中枢核心道具
- `SmartProductionEngine.cs` — 跨产业智能资源最佳联产引擎（化学/酿酒/净水/播种/熔炉）
- `SmartSortEngine.cs` — 合并堆叠 + 避让保护增强型一键整理
- `ControlPanelUI.cs` — 游戏原生风格 6 标签页总控面板

---

## 📜 开源协议 (License)
本项目基于 [MIT License](LICENSE) 开源。
