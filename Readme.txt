# udonAtmos

**neunOrchid**

给 VRChat / Unity 世界用的时间、天气、风力系统（UdonSharp），外带游戏内菜单控制和一套编辑器工具。

## 功能

- **时间系统**：太阳/月亮角度、昼夜过渡，支持快捷预设。
- **天气系统**：云量、雨幕、地面湿度联动，切换时匀速平滑过渡。
- **风力系统**：风向/风速全局控制，带障碍物绕流烘焙和纯风向箭头预览（箭头随风速变长、变色）。
- **菜单控制**：一键生成 World Space 游戏内菜单，直接控制时间、天气和风力。
- **编辑器工具**：
  - `neunOrchid → udonAtmos Installer`：一键安装 / 修复场景配置
  - `neunOrchid → udonAtmos`：编辑器里直接调参数看效果
  - `neunOrchid → udonAtmos Wind Field Baker`：烘焙 4 向 / 8 向风场贴图
  - `neunOrchid → udonAtmos Image Stitcher`：多张同角度截图斜切拼接（无分割线，可调比例），自动加品牌水印

编辑器支持 EN / 日本語 / 中文 切换。

## 字体

`Branding/` 里的 `Cinzel`、`Shippori Mincho`、`Source Han Serif CN` 都是 OFL 1.1 开源字体。