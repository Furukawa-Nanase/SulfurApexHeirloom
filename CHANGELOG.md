# Changelog

## 0.0.1-beta — 2026-12-17

### 更名与发布信息
- Mod 显示名由 `Sulfur Apex Karambit` 改为 **Sulfur Apex Heirloom**，版本号设为 `0.0.1-beta`。
- 保持 `sulfur.karambit.heirloom` GUID、程序集/命名空间 `SulfurKarambit`、旧设置键前缀不变，以兼容已有配置与部署路径。
- 添加项目 README、Beta 版状态说明与已知问题；仓库只包含源码和文档，不包含运行时资产。
- 构建项目支持通过 `GmodApex` 属性指定本地资产目录；未提供资产时仍可编译。

### 已完成功能快照
- 独立第一人称传家宝视图与 9 把传家宝选择、皮肤切换、游戏内 Mod 设置。
- TestRoom 无光测试房、颜色设置、测试房内停雪。
- MeleeBridge：LMB/MB5 共用原版近战伤害管线；MB5 按下沿立即触发一次近战且不依赖松键；连招排队并在 `hitE + 0.1` 秒切段；攻击 Recover 阶段可重新起手；原版 Wakizashi 挥砍音与手臂/握柄显示被压制；动画 1× 播放。
- 空手 `InventorySlot.None` 自动由传家宝视图替代，且原版武器选择器可切回已有武器。

### 尚未完成
- Apex 原版特效链路（粒子、多输出 RGdp 合成等）未完整实现；钴蓝匕首缺失 `dlight`、`ring_sparks`、`head_energy` 等子效果，blade idle 还缺 8 个子层。
- 部分移动/检视动画的音效尚未逐项映射；早期未移植传家宝已移除。
- 无自动化测试/CI；运行时资产需自行导出并放入插件目录，仓库不附带。

### 已知问题
- 空手替换按帧轮询 None，特殊 Running 过场中可能提前显示传家宝；按空槽可能重播拔出动画。
- 极快点击可能跨 `UpdateControls` 采样漏掉；连招切段为固定 `hitE + 0.1` 硬切。
- 原版 Wakizashi 其他音效路径未完全确认静音。
- 材质与视觉细节可能和 Apex 原版存在差异；最新改动未完成全面实机回归。
