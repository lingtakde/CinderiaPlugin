# CinderiaPlugin

Unity 游戏 **灰烬之国（Cinderia）** 的游戏内修改菜单插件。

- 仓库地址：<https://github.com/lingtakde/CinderiaPlugin>

## 界面预览

![玩家页面](docs/images/player.webp)

| 战斗 | 道具 |
| :---: | :---: |
| ![战斗页面](docs/images/combat.webp) | ![道具页面](docs/images/items.webp) |
| **传送** | **立绘预览** |
| ![传送页面](docs/images/teleport.webp) | ![立绘预览](docs/images/portrait.webp) |

## 前置需求

游戏本体**只需安装 BepInEx 5**，无需安装其他插件：

- **BepInEx 5（Windows x64 / Mono 版）**（实测版本 `5.4.23.5`）
  - 仓库：<https://github.com/BepInEx/BepInEx>
  - 下载：<https://github.com/BepInEx/BepInEx/releases>
  - 请下载 **`BepInEx_win_x64_5.4.23.x.zip`**，不要使用 BepInEx 6 或 IL2CPP 版本。
- **HarmonyX**（<https://github.com/BepInEx/HarmonyX>）：已内置在 BepInEx 5 中，无需单独安装。

## 安装步骤

1. 将下载的 `BepInEx_win_x64_5.4.23.x.zip` 解压到游戏根目录（`Cinderia.exe` 所在文件夹）。
2. 启动一次游戏到主界面后退出，让 BepInEx 自动生成 `BepInEx\plugins` 目录。
3. 确认游戏已退出，将 `CinderiaPlugin.dll` 复制到 `<游戏目录>\BepInEx\plugins\`（只需这一个文件）。
4. 重新启动游戏即可。

## 使用方法

### 快捷键与操作

- **`` ` `` 键**（`Tab` 上方）：打开 / 关闭菜单
- **`F8` 键**：开关自动战斗（可在「战斗」页更换）
- **列表**：单击选中，双击或点击底部按钮执行
- **数值**：直接点击输入，回车生效、`Esc` 取消，支持 `1.5万`、`300k` 等简写
- **窗口**：拖动顶部标题栏可移动位置，松手后自动保存

### 主要功能

- **玩家**：满血满蓝、上帝模式、无限魔力、时间流速、属性增强与直改
- **战斗**：清除所有敌人、秒杀最近敌人、自动战斗与自动进下一关、无冷却、自定义伤害
- **背包**：资源修改、免费施放、已拥有卡牌管理与收藏一键获取
- **传送与进度**：传送到任意地图、指定关卡奖励、重开房间、角色解锁、存取档与开发者菜单
- **生成**：获取道具、符文、技能与升级、施加/移除临时 Buff、生成敌人
- **视觉与特效**：敌人方框 ESP、菜单缩放与外观特效、播放游戏特效

### 注意事项

- 内置离线补丁，无需连接 Steam 即可运行（成就不做同步）。
- 「进度 → 解锁全物品」不改存档、关闭即恢复；**「进度 → 解锁全部内容」会永久修改存档且无法撤销**，使用前请先备份存档目录：
  ```text
  %USERPROFILE%\AppData\LocalLow\MyACG Studio\Cinderia
  ```

## 配置与日志

- 插件配置：`<游戏目录>\BepInEx\config\CinderiaPlugin.cfg`
- 运行日志：`<游戏目录>\BepInEx\LogOutput.log`（加载成功会记录 `插件已加载`）
