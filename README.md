# Sulfur Apex Heirloom

SULFUR 的 BepInEx 第一人称传家宝 Mod。它把多把 Apex Legends 传家宝以独立第一人称视图模型带入游戏，并提供游戏内设置面板和本地测试房。

> **当前版本：0.0.1 beta（暂定测试版）**
> 测试环境：SULFUR v1.1.1 / BepInEx 5.4.23.4 / Windows x64 / .NET SDK 8
> 这是早期测试版。源码仓库只包含源码与文档，不包含游戏或 Apex Legends 的资源文件；GitHub Release 的完整运行包附带裁剪后的运行资产与钴蓝匕首本地依赖，解压即可使用。

## 已完成内容

### 传家宝与外观
- 9 把可切换传家宝：猛禽之爪、恶灵苦无、动力小子蝴蝶刀、亡灵死神镰刀、冷钢武士刀、艾许双节棍、棒球棍、探路者拳套、钴蓝匕首。
- 按“专属 / 通用”分类选择；每把传家宝可独立开关，并提供可选皮肤：猛禽之爪 8 套、恶灵苦无 3 套、动力小子蝴蝶刀 3 套、亡灵死神镰刀 2 套、冷钢武士刀 4 套、棒球棍 4 套、探路者拳套 2 套；艾许双节棍与钴蓝匕首为单外观。
- 使用导出的原版模型、材质、动画、音效与贴图；钴蓝匕首支持刃/握柄主题与 Power/Effect 设置，手臂模型为“虚空行者”。
- 独立第一人称视图：拔收、待机、奔跑/行走、跳跃/落地、蹲伏、滑铲、检视、攻击等状态；视图在 `Options → Mod 设置 → Sulfur Apex Heirloom` 中有缩放、位置、颜色和效果等设置。
- 原版传家宝音效经 `KarambitAudio` 播放；正在逐步补齐检视、挥砍、命中、移动等动作的映射。

### 近战（MeleeBridge）
- 手持传家宝时，**鼠标左键（LMB）和鼠标侧键 5（MB5）共用同一套近战逻辑**，均调用原版武器/伤害管线，不修改伤害数值、范围或命中规则。
- **MB5 按下即触发一次快速近战**：不需要松开，按住不会连发；传家宝视图若原本未激活，会直接进入攻击视图，攻击结束后恢复之前的武器/空手。
- 左键单击有伤害；攻击中再次按 LMB 或 MB5 会排队下一段，在 `hitE + 0.1` 秒直接衔接，不插入后摇；停止连按的最后一段才进入后摇或恢复上次武器。
- 伤害判定由传家宝攻击动画的 `hitS..hitE` 窗口驱动原版 `Weapon.SetSlashColliderState` / `MeleeCollider`，每段开始时清空命中列表，保证同一段只结算一次。
- 近战期间按 `1×` 原速播放传家宝动画，不缩放动画速度；压制原版 Wakizashi 的挥砍音、原生手臂/握柄与该武器的伤害事件。
- 后摇（Recover）中按 LMB/MB5 可直接开启新一段链；不会重复 Charge 或叠加命中。
- **空手状态替换**：当游戏进入真正的空手槽（`InventorySlot.None`）时自动切换到手持传家宝视图，并使用上述近战逻辑；可通过原版武器选择键切回已有武器。
- 默认按键：传家宝切出/收起 `3`（`Karambit_ToggleKey`），检视 `F`（`Karambit_InspectKey`）；插件会把原版 Slot3/4/5 道具快捷键改到 `4/5/6` 避免冲突。按键可在 Mod 设置中修改。

### TestRoom（测试用）
- 插件目录存在 `TestRoom.txt` 时，在游戏场景中围绕相机生成无光黑色测试房，用于观察模型、材质与光照效果。
- 测试房颜色可通过 `特效 → 测试房颜色` 设置（key `Karambit_TestRoomColor`，10 种颜色），并会停用测试房内的 FallingSnow，不影响全局天气。

### 构建
- 提供 `sulfur-karambit/SulfurKarambit.csproj`，可编译为 `SulfurKarambit.dll`；`katar.surface` 已随仓库附带。
- 本地构建：`dotnet build sulfur-karambit/SulfurKarambit.csproj -c Release`。安装游戏或资产目录不同时可用 `-p:GameDir=<SULFUR目录>` 和 `-p:GmodApex=<gmod_apex目录>` 覆盖。
- **没有 `gmod_apex` 导出资产时仍可编译**，但输出了错误的空资源包不能直接运行；有资产时构建会自动把 `runtime_assets`、`textures`、`sounds` 复制到输出目录（约 2.4 GB）。

## 未完成内容

- **原版特效还原未完成。** 当前传家宝以独立视图模型与材质呈现，尚未接入 Apex 原版完整的粒子/后期/多输出合成管线。
  - 钴蓝匕首 `P_art_MOB_power_idle_FP` 的 6 个子效果中，现有五层 RGdp 仅覆盖 2 个 Render models；`dlight`、两个 `ring_sparks`、`head_energy` 尚未实现，`P_art_MOB_blade_idle_FP` 还缺 8 个子层。
  - 原版引擎合成路径、运行时 CBuf/ModelInstance、曝光及 UV 动态参数尚未取得；本版本**不会**用自制 Shader、粒子贴图或旧 KatarLight 程序层冒充原版特效。
  - 其余传家宝的原版特效链路也未逐项完成。
- 传家宝皮肤/手臂模型尚不完整：艾许双节棍与钴蓝匕首没有多皮肤；手臂只有“虚空行者”。
- 早期版本中的 `beam_saber`、`twin_razors`、`wraith_whip`、`beam_whip` 等未移植传家宝已从代码中移除，不在本版本内。
- 部分移动/检视动作的标签音效尚未独立映射；尚未逐个动作核对 Apex 原版全部音效与动画细节。
- 没有自动化测试或 CI；源码仓库不附带运行时资产，GitHub Release 的完整运行包附带裁剪后的运行资产与钴蓝匕首本地依赖（`runtime_assets/kobalt_support`），无需手工配置本地路径。
- 没有多语言；界面与设置项主要为中文。

## 已知问题与风险

- 本版本是开发期构建，最新改动只做过编译和静态调用链核对，部分行为仍依赖使用者实机验证。
- 空手自动替换目前按帧轮询 `weaponCurrentSlot == None`：正常 Running 且光标隐藏时生效；若某些过场/特殊玩法在 Running 下临时设为 None，可能提前显示传家宝。空手时按空槽可能触发一次拔出动画重播。
- 极快点击如果在两次 `UpdateControls` 采样之间完成按下并抬起，可能漏触发一次（沿用原版 `IsPressed` 边沿采样，未改 `WasPerformedThisFrame`）。
- 连按切段使用固定的 `hitE + 0.1` 秒硬切，衔接节奏可能随动画/帧率显得突兀，后续可调。
- Wakizashi 除 `Weapon.ShootSound` 外可能还有其它音效路径，尚未确认是否全部静音。
- 模型、材质、着色效果由导出资产生成，与原版 Apex 画面可能存在差异；特别是缺少原版 VFX 时检视/攻击视觉不完整。
- 未知的游戏更新、其它 Mod 或不同 BepInEx 版本可能导致不兼容；建议先备份存档与插件目录。
- 修改源码前请保留现有 `sulfur.karambit.heirloom` GUID、程序集名 `SulfurKarambit` 与设置键前缀，以免已有设置/部署目录失效；当前版本仅将显示名称改为 Sulfur Apex Heirloom。

## 安装

1. 安装 BepInEx 5.4.23.4（x64）到 SULFUR 游戏目录。
2. 下载 Release 的 `SulfurApexHeirloom-0.0.1-beta-win64.zip`，解压得到 `SulfurKarambit/` 文件夹，将其放到 `BepInEx/plugins/` 下（最终为 `BepInEx/plugins/SulfurKarambit/SulfurKarambit.dll`）。完整包已含 `katar.surface`、`runtime_assets`、`sounds` 和钴蓝匕首本地依赖，无需再放本地资产目录或设置环境变量。
3. 启动游戏，在 `Options → Mod 设置 → Sulfur Apex Heirloom` 中配置传家宝、按键和效果。
4. 需要测试房时，在插件目录新建空文件 `TestRoom.txt`；不需要时移除。
5. 从源码构建时，将导出的 `gmod_apex` 目录放在仓库上一级（与 `sulfur-karambit/` 同级）后执行构建，或用 `-p:GmodApex=<目录>` 指定；构建出的运行目录需包含上述完整资产才能使用。

## 从源码构建

```powershell
dotnet build sulfur-karambit/SulfurKarambit.csproj -c Release -p:GameDir="D:\Programe Files\Steam\steamapps\common\SULFUR" -p:GmodApex="..\gmod_apex" -o build
```

- 仅编译（不带 `gmod_apex`）也会成功，用于检查 C# 源码；运行时仍需要资产。
- `GmodApex` 默认指向 `..\gmod_apex`，目录不存在时自动跳过资产复制。
- 生成的 `SulfurKarambit.dll` / `SulfurKarambit.pdb` 与 `katar.surface` 位于输出目录。

## 仓库结构

```
sulfur-karambit/                 BepInEx 插件源码（C#，netstandard2.1）
sulfur_content/KatarSurface/     katar.surface 构建产物及原始/反编译着色器参考源
README.md                        本文件
CHANGELOG.md                     版本变更与已知问题记录
```

## 版本记录

详见 [CHANGELOG.md](CHANGELOG.md)。0.0.1 beta 是当前唯一发布基线，后续版本会继续补齐原版特效、音效映射和实机验证项。

## 资产与版权声明

- 源码仓库不包含 SULFUR 游戏文件，也不包含 Apex Legends 的模型、贴图、音频等第三方资源；GitHub Release 的完整运行包包含由游戏/Apex Legends 导出的运行资产。
- 这些资产受各自版权条款约束，请自行确认来源与使用权限；如权利人不允许分发，请仅使用源码并在本地准备资产。
- 代码部分为满足 SULFUR 模组功能而编写；如无另行说明，作者保留全部权利。
