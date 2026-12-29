<div align="center">

# 弹仓助手 · Buckshot Coach

**Windows 上的《恶魔轮盘》独立辅助窗口**

看下一发的实弹概率，选道具组合，预判对手可能的反击。

### [下载 Windows 完整版 ZIP](https://github.com/Mor16rty/buckshot-coach/releases/latest/download/Buckshot-Coach-Windows.zip)

[查看最新版本](https://github.com/Mor16rty/buckshot-coach/releases/latest)　·　[仅下载手动版 EXE](https://github.com/Mor16rty/buckshot-coach/releases/latest/download/Buckshot-Coach.exe)　·　[详细使用说明](./使用说明.txt)　·　[反馈问题](https://github.com/Mor16rty/buckshot-coach/issues)

</div>

| 单人 · 看懂概率变化 | 联机 · 选择目标 |
| :---: | :---: |
| ![单人窗口，当前实弹概率 33.3%，逆转后为 66.7%](docs/solo.png) | ![联机窗口，已确认实弹，建议用手锯攻击 3 号，注意 2 号的反击](docs/multi.png) |
| 剩 1 实 3 空，手机已提示第 4 发为空。当前实弹概率为 1/3，使用逆转器后变为 2/3。 | 当前已确认实弹，3 号只剩 2 血。手锯可以解决这个目标，但 2 号仍可能验弹后使用手锯。 |

以上为模拟局面下的实际窗口。顶部百分比表示当前弹种概率，橙色文字提示对手可能的行动。

## 第一次使用

**想自动同步，下载完整 ZIP 并全部解压。** 只想手动记弹，直接运行单独的 EXE 即可。GitHub 自动生成的 `Source code` 供开发者使用。

1. **找到游戏目录。** 在 Steam 中浏览《恶魔轮盘》的本地文件，找到包含 `Buckshot Roulette.exe` 的文件夹。
2. **检查启动路径。** 用记事本打开 `启动游戏（自动同步）.cmd`，把 `GAME` 改为上一步的文件夹。默认路径如下，已匹配可跳过。

   ```bat
   set "GAME=F:\SteamLibrary\steamapps\common\Buckshot Roulette\Buckshot Roulette_windows"
   ```

3. **先开游戏，再开助手。** 打开 Steam，双击启动脚本，进入游戏后打开同目录的 `弹仓助手.exe`。看到左上角显示「自动同步」后，等待本轮公开装填。

平时从 Steam 游戏库启动的玩家，也可以在助手里点「展开」→「复制 Steam 启动选项」，按[使用说明](./使用说明.txt)设置一次。两种启动方式任选其一。

## 对局中怎么看

| 场景 | 助手如何处理 |
| --- | --- |
| 装填、开枪、啤酒退弹 | 按公开数量和已发生的事件更新剩余实弹与空弹。遇到未知弹，显示概率区间。 |
| 放大镜、手机、逆转器 | 记录本人已看到的提示。退弹后提示位置前移，逆转只影响当前发。 |
| 单挑 | 比较开枪、退弹和保命选择，考虑对方的手铐、手锯、回血和偷取机会。 |
| 多人 | 按座位区分血量和道具，结合公开出手方向与干扰状态，分别给出攻击目标和反击提示。 |

使用道具后等建议更新再拿枪。已经拿枪时，助手只推荐射击目标。显示「预判」表示尚未确认轮到你。

## 常见问题

<details>
<summary>为什么一直显示「游戏未连接」或「旧版同步」？</summary>

同步脚本只在游戏启动时加载。退出游戏后用完整包里的启动脚本重开，或检查 Steam 启动选项是否仍指向旧目录。只重开助手或重开一局不会加载新版脚本。

</details>

<details>
<summary>手机提示漏记，或者剩余数量对不上怎么办？</summary>

展开窗口，选择提示对应的「第几发」，点「标实」或「标空」。第 1 发指当前发。若数量也有误，先输入剩余数字并点「装填 / 校准」，再补录提示。校准会清除已有提示和反转状态。

</details>

<details>
<summary>助手被游戏遮住，或想停用自动同步怎么办？</summary>

尝试将游戏切到窗口模式，并开启助手置顶。要停用同步，从 Steam 启动选项中移除助手的脚本参数，或不再使用配套启动脚本，然后正常重启游戏。

</details>

## 兼容性与使用边界

- 面向 Windows，基于 Steam 版《恶魔轮盘》`v2.2.0.6` 测试。游戏更新可能影响同步。
- 助手只使用公开事件及本人可见提示，不读取枪内排列、对方手机或放大镜结果，不截图、不代打、不改变游戏速度。
- 联机已做本地场景测试，尚未完成真人整局验证。请遵守房间规则，建议仅在所有参与者知情的私人房间使用。
- 下载校验值见 [SHA256SUMS.txt](https://github.com/Mor16rty/buckshot-coach/releases/latest/download/SHA256SUMS.txt)。发布包不包含游戏本体。

## 构建与测试

在安装了 .NET Framework 4.x 编译器的 Windows 上，从项目根目录运行以下命令。测试期间会短暂显示助手窗口。

```powershell
.\build.cmd
.\build.cmd test
```

| 文件 | 用途 |
| --- | --- |
| [Coach.cs](Coach.cs) | 桌面窗口、同步解析、概率计算 |
| [Planner.cs](Planner.cs) | 道具组合、目标选择、反击提示 |
| [Strategy.cs](Strategy.cs) | 对手状态和单挑推演 |
| [bridge.gd](bridge.gd) | 本地公开事件同步 |
| [tests](tests/) | 回合、道具、随机局面与窗口回归测试 |

[提交问题](https://github.com/Mor16rty/buckshot-coach/issues/new)时请附上游戏版本、单人或联机模式、当时的公开弹数与道具，以及预期和实际建议。请隐去玩家姓名和账号信息。
