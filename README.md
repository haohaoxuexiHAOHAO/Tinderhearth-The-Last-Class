# 火种：最后一届 · 代码仓

2D 像素风废土题材的**经营建造 + 关卡制动作 RPG**。Godot 4.7.2（.NET 版）+ C# `net10.0`。

设计与需求**不在本仓**，在并列的设计仓 `Tinderhearth-The-Last-Class-Docs/`。两个仓库是工作区下的
兄弟目录，本文提到设计仓的文件时都写它的仓内相对路径（不做跨仓链接 —— 那种链接在 GitHub 上解析不了）。

## 恢复上下文的顺序

1. 设计仓 `README.md` → `spec/` 下的 `prd-*.md`（当前需求）→ `spec/issues/README.md`（待办与进度）
2. 本文 → [ARCHITECTURE.md](./ARCHITECTURE.md)（分层与边界）→ `CONVENTIONS.md`
3. 以代码和测试为准

命名与风格规范见 [CONVENTIONS.md](./CONVENTIONS.md)（`ENG-4`，2026-09-02 建立）。

## 怎么验收

```
python tools/verify.py
```

**门禁只调这一条。** 它把验收那一串步骤串起来 —— 有哪几步以 `tools/verify.py` 里那张步骤表为准，
每一步判什么写在那一步的说明里，这里不抄。逐步日志落到
`logs/verify/<时间戳>/`（不入库），同目录写一份带起止时间戳的 `summary.md`。失败即停 ——
后一步依赖前一步的产物，硬跑下去只会产出误导性的失败。

**标准输出每步只有一行**，详细的东西都在日志里。不做成整轮一行是因为那样看不出是哪一步炸的，
必须先打开日志才能定位，而这条命令的用途正是快速判断这一轮能不能收。

**入口住在代码仓而不是设计仓**：被验收的对象全在这里，底层命令的工作目录也都是本仓根。
放设计仓就得跨目录去找兄弟仓，等于让守卫依赖工作区的目录布局。它启动时会确认同级有
`project.godot` 与 `.sln`，不在就拒绝执行 —— 两仓各有一个 `tools/`，靠命名区分依赖记性，
靠落点自检才能自动检出。

重点不在省几次敲键盘，在于**每步都另找一个量具核对产物**，因为每一步的退出码都骗过人：

| 步骤 | 除退出码之外还核对什么 |
| --- | --- |
| 命名 | 磁盘上的名字**等于**代码与导出预设里写死的 `res://` 路径，逐段比大小写（不用 `Path.exists()`，它在 Windows 上不区分）。规则本体在 [CONVENTIONS.md](./CONVENTIONS.md) 的「文件与目录命名」一节 |
| 行尾 | git 管的文本文件行尾必须符合 `.gitattributes`。认不出 `check_eol.py` 输出形状就判失败（`ENG-11`） |
| 构建 | 自己数错误行；认不出 `dotnet build` 的输出形状就判失败，不闭眼签字 |
| 测试 | 运行器报的条数**等于**从测试源码静态数出来的条数，两个来源互相独立（踩坑记录 29） |
| 导出 | 先清空 `export/` 再导，于是「文件存在」＝「本轮生成」；再**解开 `.pck` 逐条看清单**查泄漏（踩坑记录 33） |
| 跑产物 | 真启动导出的 exe，从引擎 `--log-file` 的日志确认 C# 侧跑到了内容载入完成 |

**命名与行尾排在最前面**：两步都是纯 Python，不编译不起引擎，最快；而坏行尾与错大小写都不该
有机会被带进包。

两个附带用法：`--upto names|eol|build|test|export` 只跑到某步（前置步骤一定跟着跑，所以跑不出旧
产物；范围不完整时摘要会写明「不能当一次验收」）；`--manifest [某个.pck]` 不跑任何步骤，
只把包内清单打出来。

**本脚本没有自证入口了**（`selfcheck_verify.py` 随 `ADR-0009` 一起删除，「改了守卫必须自证」那条
纪律同时取消）。代价要写明：**一个什么都不检的脚本也会全绿**，所以它坏了没有东西能发现，只能靠
改它的人自己复核。复核的省事办法是临时弄坏一样东西（改反一个文件的行尾、往包里塞一个 `.cs`），
确认它真的报出来再改回去。

### 曾经有过的一批专项守卫，已经全删

`ADR-0009`（设计仓 `decisions/`）把表现层的验证交还给作者在 Godot 里实机看，于是这些入口
连同它们的自证一起删除了：`check_scaling`／`check_camera`／`check_hud`／`check_worldui`／
`check_input_map`／`check_assets`／`gen_placeholders`／`import_role_sheets`／`inspect_art_inbox`／
`harness_shot`、素材登记表 `asset-registry.json`、五个图形探针（`player_dev`／`hit_feedback_dev`／
`depth_dev`／`combat_debug_dev`／`blocking_dev`）与它们的 dev 场景，以及全部 `selfcheck_*`。

**写在这里是为了让下一次「这条规则的执行体在哪」有个答案。** 它们守过的约定（界面不写死坐标、
输入只走 `InputRouter`、只有一个相机类、世界空间 UI 不挂到 Hud 层、不覆盖 `TextureFilter`、
像素不用半透明）**规则全部仍然有效**，见 `CONVENTIONS.md` 与 `ARCHITECTURE.md`；变的是它们现在
**只有约定、没有门禁** —— 违反的表现是画面上看得出来的东西，由作者实机验收。

判断一个新入口该不该存在，用同一把尺子：**它判的东西在 Godot 里看不看得出来。** 看得出来的交给
作者，看不出来的（规则层逻辑、发行包泄漏、字体授权、数值平衡）才写成入口。

### 工具链依赖

现存入口（`verify.py`、`check_names.py`、`check_eol.py`、`loglib.py`、`run_local_check.py`）全是**纯标准库**，
clone 完直接能跑，不装任何东西就能验收。

`tools/requirements.txt` 里钉着 Pillow，给读写 PNG 的那几个入口用；是哪几个、为什么不手写解码器，
写在那个文件里。

下面四节是构建、测试、导出与行尾四步各自的原始命令，单独调试时用得上。行尾那一步是
`python tools/check_eol.py`（修复行尾：`python tools/check_eol.py --fix`）。

## 像素字体怎么进来的

主字体是 [ADR-0008] 选定的**缝合像素字体 12px 比例模式 简体版**，落在
`assets/fonts/fusion-pixel-12px-proportional-zh_hans.ttf`。原先有登记表逐次核 SHA256，
那条链随 `ADR-0009` 删除；**授权侧仍有两道执行体**：设计仓 `python tools/audit_fonts.py`
核授权原文与上游来源，代码仓 `verify.py` 解包时核「包里有字体数据就必须有许可证」（`ART-3`）。
旁边的 `LICENSE-OFL.txt` 必须随发行 —— OFL 第 2 条要求每份拷贝都带许可证与版权声明。
这两条留着的理由是**法律合规在实机里看不出来**。

**换版本是三步，刻意不做成一条命令** —— 它一年也不会跑第二次，而每次都必须重读 ADR：

1. 设计仓 `python tools/audit_fonts.py --only fusion-12px`：下载、核授权原文与上游七环、
   量字形覆盖与度量。下载物落 `temp/font-audit/`。
2. 把 `.ttf` 与 `LICENSE-OFL` 复制进 `assets/fonts/`。
3. 在 Godot 里重新导入这个 `.ttf`（或跑一次 `<Godot> --headless --path . --import`），
   让 `.ttf.import` 的参数真的生效，然后**实机看一眼中文有没有脏边**。

**第 3 步不能省。** 2026-08-31 实测：改了 `.ttf.import` 的 `[params]` 却没重新导入，
游戏读到的还是上一次烘出来的 `.fontdata` —— 抗锯齿仍是灰度，12px 中文多一圈半透明脏边，
**一句报错都没有**。那十项渲染属性的期望值在 `rules/UI/PixelFont.cs`；原先有守卫拿引擎自报值
逐项比对，守卫已删，现在靠这一步的实机确认 —— 脏边是肉眼看得见的东西。

## 怎么构建

```
dotnet build
```

三个工程一起编：Godot 工程本体、规则层、规则层测试。

## 怎么跑测试

```
dotnet run --project tests
```

**刻意不用 `dotnet test`。** xunit.v3 生成的可执行文件是 xunit 自己的 in-process 控制台运行器，
不是 Microsoft.Testing.Platform 测试模块，而 .NET 10 的 `dotnet test` 会用 MTP 协议去问它，
结果是「Zero tests ran」。四种开关都试过，诊断与结论记在设计仓 `reference/踩坑记录.md` 第 30 条。
直接跑可执行文件是 xunit v3 的一等路径：退出码两个方向都可信（全过 0、有失败 1，均已实测）。

看结果时**核对测试数量，不要只看它说没说「通过」** —— 理由见踩坑记录第 29 条。

## 怎么导出

```
<Godot 可执行文件> --headless --export-release "Windows Desktop"
```

产物落在 `export/`（产物不入库，只有那个让 Godot 不扫这个目录的 `.gdignore` 入库：没有它的话，
在编辑器里再导一次会把上一次的产物打进包）。**导出命令的退出码不可信** —— 必须另行校验产物文件确实生成、
并实际运行产物看它有没有起来。这些都已经串进 `python tools/verify.py`，日常别单独敲这条。

`rules/`、`tests/` 与 `tools/` 各有一个 `.gdignore`，让 Godot 的资源扫描跳过它们，否则源码与
`obj/`／`bin/` 中间产物会被打进发行包（实测过：包从 8.5 KB 变成 182 KB，其中含带本机绝对
路径的 `project.assets.json`）。`logs/` 的那份由 `verify.py` 现场补，因为该目录不入库。

**新增 `res://` 下不含 Godot 类型的目录时，同时放一个 `.gdignore`。** 这条现在有执行体了：
验收入口会解开 `.pck` 逐条比对，泄漏当场判失败 —— 而泄漏本身是不会报错的。

## 怎么跑游戏

用 Godot 编辑器打开本目录，或者：

```
<Godot 可执行文件> --path . 
```

启动场景是 `scenes/base/base.tscn`：主角的废弃基地。从基地北边那条出口往北推着走，进城区那几张图（`scenes/city/` 下，灰盒）；
在酒馆区站到锈月酒馆门口点鼠标右键，进酒馆里面（`scenes/interior/` 下）。哪张图挨着哪张图、门通向哪在 `data/maps/`，
换图在 `src/World/Maps/MapTravel.cs`。在酒馆里的委托板上接一条、在准备页点出发，过加载页（`scenes/loading/loading.tscn`）进那一条的战斗区域
（`scenes/battle_areas/` 下，哪一块用哪个场景在 `data/battle_areas/`），清掉要清的目标、走回入口撤离，或者打输了，过回家的加载页回到基地；
这一趟用掉的时间与精力在收场时一次扣掉，冒险评级跟着涨或掉（`rules/Combat/ExpeditionSettlement.cs`），
回家之前先弹一屏这一趟的账（`src/UI/ExpeditionResultPanel.cs`）。
打一场仗那一间屋是 `scenes/battle/battle.tscn`，
在编辑器里打开它按 F6 单独跑，或者在基地里按调试键进去、打完回到基地（`src/World/Base/BattleTrip.cs`，键登在
`rules/UI/DebugKeys.cs`）。启动时那几件事（钉住区域设置、
建可写目录、把全部内容读一遍、打启动日志）在 `src/Startup.cs`，登记成自动加载，跑哪个场景都先跑它；
导出冒烟认的就是它打的那几行。教学关与开局流程都还没有。

## 目录

| 路径 | 是什么 |
| --- | --- |
| `project.godot` | Godot 工程配置。`aspect="expand"` 与 mobile 渲染方式是有意的，见 ARCHITECTURE |
| `Tinderhearth-The-Last-Class.csproj` | Godot 工程本体，碰引擎的代码都在这个程序集 |
| `assets/fonts/` | 像素字体与它的 OFL 许可证。渲染参数在同名 `.ttf.import` 里，见下节 |
| `src/` | 场景、节点、输入、显示与文件 I/O |
| `rules/` | 判定与结算规则，**不引用 Godot** |
| `tests/` | 规则层测试 |
| `data/` | 外置内容：配置、文本与各类内容定义，一类一个目录，有哪几类看目录本身 |
| `scenes/` | 场景文件 |
| `tools/` | 本仓的 Python 入口：`verify.py` 验收总入口（有哪几步以它那张步骤表为准）、`check_names.py` 命名守卫、`check_eol.py` 行尾守卫（`ENG-11`）、`loglib.py` 日志落盘共用件、`run_local_check.py` 本地一键跑；`ui_art.py` 界面素材生成器（把工作区根 `art-source/self-material/ui/` 里的模板切成 `assets/self-drawn/ui/` 下的件，只做拆解与拼接，用法在它文件头）；`check_art.py` 交图核对（作者交图后按需跑，核色板、硬 alpha、尺寸这类事实，不进 `verify.py`）；`tilled_wet.py` 照干耕地那张写出湿耕地那张（锈红每一档换成同一档的湿耕地色，形状不改；改了干那张就重跑，湿那张有人手改过就停）。专项守卫与图形探针那一批已随 `ADR-0009` 全删 |

分层的理由、mod 加载路径与各系统的模块边界都在 [ARCHITECTURE.md](./ARCHITECTURE.md)。

## 现在有什么、没有什么

**有**：工程骨架、规则层与测试底座、内容与 mod 的加载链路、`ENG-5` 四条零成本预留、
验收总入口（`ENG-3`）。`UI-1` 已落地的部分：逻辑分辨率与缩放链路（`UI-3`）、界面层级与导航栈
（`UI-6`）、输入映射（`UI-7`）、相机五项行为（`UI-5`）、像素字体与主题（`UI-8`）。

**没有**：世界空间 UI 只接上了打一场仗那一屏（头顶的血条、状态小图标、瞄准时写的数与伤害数字）与出口旁写的那边是哪，
都挂 `UILayer.WorldSpace`；读条还没有调用方。相机只有行为、还没接进场景，建造界面与演出系统本身都不在（`UI-5` 只做到
演出「能接管能归还」这个接缝）。玩法数值代码里也**刻意没有**：设计仓 `design/数值模型.md` 已给出
公式与参数表，要跑起来非有一个数不可的写在 `data/config/` 下、标明占位 —— HUD 显示的量一律由视图模型传入。基地 HUD 左下那一块
（`src/UI/BaseHud.cs`，那支精力）的代码在，现在没有场景摆它；资源条怎么动那几个调好的量在 `assets/self-drawn/ui/gauge_motion.tres`，
打一场仗那一屏的血条已经接着它，摆那一块时也接它。
