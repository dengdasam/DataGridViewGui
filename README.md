# DataGridViewGui（.NET 10 + SQLite 版）

WinForms + DataGridView 的增删改查示例，**目标框架 .NET 10（`net10.0-windows`）**。

演进路径：Access（`Test.accdb` + `OleDb`）→ SQLite（.NET Framework 4.7.2 + `System.Data.SQLite`）→ **SQLite（.NET 10 + `Microsoft.Data.Sqlite`）**。

## 为什么从 .NET Framework 迁到 .NET 10

| 维度 | .NET Framework 4.7.2 | .NET 10 |
|---|---|---|
| 项目格式 | 旧式 MSBuild，手写 `<Compile Include>`、`<ProjectGuid>`、packages 引用 | SDK 风格，`.cs` 自动包含，一行 `TargetFramework` 搞定 |
| SQLite 驱动 | `System.Data.SQLite` 1.0.118（含原生 `SQLite.Interop.dll`） | `Microsoft.Data.Sqlite` 10.0.0（官方维护，自带 SQLitePCLRaw） |
| x86/x64 原生库 | 靠 Stub 包的 `.targets` 把 `SQLite.Interop.dll` 拷到 `x64\`/`x86\`，容易漏拷 | NuGet 自动带出 `runtimes\win-{x86,x64,arm64,arm}\native\e_sqlite3.dll`，无需 targets |
| 配置读取 | `App.config` + `ConfigurationManager` | `App.config` 在 .NET 10 下不再自动加载，改用环境变量 |
| 参数前缀 | `@name` | `$name`（`Microsoft.Data.Sqlite` 约定） |
| 程序入口 | `EnableVisualStyles()` + `SetCompatibleTextRenderingDefault(false)` | `ApplicationConfiguration.Initialize()` |
| 基准目录 | `AppDomain.CurrentDomain.BaseDirectory` | `AppContext.BaseDirectory` |
| 运行前提 | 装 .NET Framework 4.7.2 运行时（Win10+ 自带） | 装 .NET 10 桌面运行时（或随程序 self-contained 发布） |

> 关键差异：`Microsoft.Data.Sqlite` **没有 `SqliteDataAdapter`**，所以 `Fill` 改成手工 `DataReader` → `DataTable` 填充。这样列名、列类型、`DBNull` 都自己控制，反而比 `DataAdapter` 更可控——也不会出现 `MissingSchemaAction.AddWithKey` 对无主键结果集推断主键失败的问题。

## 改了什么

| 项 | 改前 | 改后 |
|---|---|---|
| 目标框架 | .NET Framework 4.7.2 | **.NET 10**（`net10.0-windows`） |
| 项目文件 | 111 行旧式 MSBuild | 32 行 SDK 风格 |
| 数据库 | `Test.accdb`（Access） | `Database/Test.db`（SQLite 3） |
| 驱动 | `OleDbConnection` + ACE.OLEDB.16.0 | `SqliteConnection` + Microsoft.Data.Sqlite 10.0.0 |
| 连接串 | 硬编码相对路径 `@"..\..\Database\Test.accdb"` | 环境变量 + 多候选自动寻址（见下） |
| SQL 写法 | `string.Format` 拼接 | 全部参数化 `$参数` |
| 功能 | 查 / 改 / 删 | **查 / 增 / 改 / 删 / 刷新** |
| 代码结构 | SQL 散落在各窗体事件里 | 收敛到 `CourseRepository` 数据访问层 |
| 依赖目录 | `packages/`（含 10.3 MB Stub 包） | 无，全部走 NuGet `PackageReference` |

### 顺手修掉的坑

1. **SQL 注入**：原来的 `"delete from course where ID={0}"` 和 `"where Name like '%{0}%'"`
   直接把用户输入拼进 SQL。现在全部走参数。
2. **单引号崩**：原代码里课程名一含 `'` 就报语法错误。参数化后彻底解决。
3. **`LIKE` 通配符**：用户搜 `%` 或 `_` 时，原写法会把它们当通配符。现在用
   `ESCAPE '\'` 显式转义。
4. **相对路径失效**：`@"..\..\Database\Test.accdb"` 在 `bin\Debug` 下运行时解析失败。
   改为多候选自动寻址。
5. **列名索引硬编码**：原 `Columns[0].HeaderText = "编号"` 依赖 SELECT 列顺序。
   现在按列名映射，改 SELECT 顺序不会串位。
6. **多选删除**：原来只删 `SelectedRows[0]`。现在支持多选批量删（事务包裹）。
7. **表不存在时崩**：所有读写入口都会先触发一次幂等的 `EnsureInitialized()`，
   即使调用方忘了先调 `EnsureDatabase()` 也不会报 `no such table: course`。

### 第二轮优化（体验与健壮性）

代码结构稳定后再过一遍，按"会真出问题"的优先级修的：

| # | 问题 | 后果 | 修法 |
|---|---|---|---|
| 1 | `new SqliteParameter(name, null)` | **直接抛异常** `Value must be set.`（不是存 SQL NULL，是崩） | 统一走 `Param()` / `ToDbValue()`，`null` 换成 `DBNull.Value` |
| 2 | `double.TryParse` 默认规则放行千分位 | 用户输 `2,5` **静默变成 25**，数据错了还没提示 | 改 `NumberStyles.Float` + `InvariantCulture` |
| 3 | 同上，默认放行 `NaN` / `∞` | 能通过校验并写进库，成为脏数据 | 显式 `IsNaN` / `IsInfinity` 拒绝 |
| 4 | 学分框留空被判为非法 | 新增时想不填学分，被逼着手输 0 | 空值按 0 处理，非空才校验 |
| 5 | `DeleteMany` 逐条 `ExecuteNonQuery` | N 条删除 = N 次语句往返 | 改 `WHERE ID IN ($id0,$id1,...)`，500 一批 + 同事务 |
| 6 | 每次查询都重绑 `DataSource` | 选中行跳回第 1 行，滚动位置丢失 | 记 ID + 滚动位置，绑完恢复 |
| 7 | 没设 `busy_timeout` | 两进程同时写立刻报 `database is locked` | 每次开连接 `PRAGMA busy_timeout=5000` |
| 8 | 未开 WAL | 读写互相阻塞 | `PRAGMA journal_mode=WAL`（库级持久） |
| 9 | `Name` 无索引 | 模糊查全表扫 | 加 `idx_course_name` |
| 10 | `ArgumentNullException("course")` 字符串字面量 | 重构改名时不会跟着变 | 改 `nameof(course)` |
| 11 | 表格空白区是 `AppWorkspace` 深灰 | 视觉上很脏 | 设 `BackgroundColor = SystemColors.Window` |
| 12 | 学分列显示 `4` 但库里是 `4.0` | 表格和编辑框显示不一致 | 列 `DefaultCellStyle.Format = "0.##"` |

顺手补的交互：

- 搜索框**回车**即查询（`e.SuppressKeyPress` 掉提示音）
- **双击行**直接进入修改
- 表格内按 **Delete 键**删除选中行
- 选中行时编辑/删除按钮才可用，空结果自动禁用
- 底部**状态栏**显示「当前 N 条 / 共 M 条」+ 库文件绝对路径——排查换库问题时最有用
- 行头隐藏、表头加粗、斑马纹、学分右对齐


## 运行

### 环境

- .NET 10 SDK（开发）/ .NET 10 桌面运行时（仅运行）
- 不需要安装 Access、不需要装任何数据库、不需要手动放 `SQLite.Interop.dll`

### 命令行

```bash
# 编译
dotnet build DataGridView.csproj -c Debug

# 直接运行
dotnet run --project DataGridView.csproj

# 发布成单目录（目标机器只需 .NET 10 桌面运行时）
dotnet publish DataGridView.csproj -c Release -r win-x64 --self-contained false -o publish

# 发布成免安装单文件（目标机器什么都不用装）
dotnet publish DataGridView.csproj -c Release -r win-x64 --self-contained true -o publish-standalone
```

Visual Studio 2022 / 2026 打开 `DataGridView.sln` 直接 F5 也可以。

首次启动会自动建库建表并灌入 10 条示例数据，**不需要预先准备 `Database\Test.db`**。

### 库文件在哪

按以下优先级查找（`CourseRepository.DatabaseFile`）：

1. 环境变量 `WMS_SQLITE_FILE`（绝对路径，换库不改代码）
2. 程序目录 `Database\Test.db`
3. 往上两级 / 三级 `Database\Test.db`（兼容从 `bin\Debug\net10.0-windows` 启动）

想换库只设环境变量：

```bash
# CMD
set WMS_SQLITE_FILE=D:\mydata\course.db
DataGridView.exe

# PowerShell
$env:WMS_SQLITE_FILE = "D:\mydata\course.db"
.\DataGridView.exe

# 永久设置
setx WMS_SQLITE_FILE "D:\mydata\course.db"
```

> `App.config` 在 .NET Core / .NET 5+ 下不会被自动加载，`ConfigurationManager.AppSettings`
> 读不到值——这是迁移时最容易踩的坑，所以改用环境变量。

库不存在时会自动创建，表结构见 `Database/schema.sql`。

## 表结构

```sql
CREATE TABLE course (
    ID     INTEGER PRIMARY KEY AUTOINCREMENT,   -- 课程编号
    Name   TEXT    NOT NULL,                    -- 课程名称
    Credit REAL    NOT NULL DEFAULT 0,          -- 学分
    Remark TEXT                                 -- 备注
);
CREATE INDEX idx_course_name ON course(Name);
```

## 代码结构

```
DataGridView.csproj    SDK 风格项目文件
Program.cs             ApplicationConfiguration.Initialize() + Application.Run
CourseRepository.cs    数据访问层（唯一碰 SQL 的地方）
  ├─ Course              实体（ID/Name/Credit/Remark，Credit 为 double）
  ├─ DatabaseFile        库路径解析（环境变量 > 程序目录 > 上两级/三级）
  ├─ ConnectionString    SqliteConnectionStringBuilder：ReadWriteCreate + Shared + ForeignKeys + Pooling
  ├─ EnsureDatabase()    建库建表 + 建索引 + 灌种子数据
  ├─ EnsureInitialized() 幂等包装，所有读写入口自动调用
  ├─ ApplyPragmas()      journal_mode=WAL + busy_timeout=5000
  ├─ QueryAll()          查全部
  ├─ QueryByName(kw)     按名称模糊查（ESCAPE 转义 % 和 _）
  ├─ Count()             总条数（状态栏用）
  ├─ GetById(id)         按 ID 取单条，未找到返回 null
  ├─ Insert(course)      新增，返回 last_insert_rowid()
  ├─ Update(course)      按 ID 更新，返回受影响行数
  ├─ Delete(id)          按 ID 删除
  ├─ DeleteMany(ids)     批量删，IN 语句 + 500 一批 + 单事务
  ├─ Param()/ToDbValue() 参数构造，null → DBNull.Value
  ├─ Execute()           通用非查询执行
  └─ Fill()              手工 DataReader → DataTable

Form1.cs / .Designer.cs       主窗体：列表 + 查询/刷新/新增/修改/删除 + 状态栏
alterForm.cs / .Designer.cs   编辑窗体：新增和修改共用（ID=0 为新增）
Database/schema.sql           建表脚本（结构说明用，程序不读取，靠代码建表）
                              Test.db 不入库，首次运行自动生成
```

## 已删除的旧文件

迁移到 SDK 风格后这些不再需要，已从仓库移除：

- `Properties/AssemblyInfo.cs` — SDK 项目自动生成程序集属性，保留会 CS0579 重复属性
- `packages.config` + `packages/` 目录 — 改用 `PackageReference`
- `App.config` — .NET 10 不自动加载，配置改环境变量
- `Properties/Settings.settings` + `Settings.Designer.cs` — 未使用

## 已验证

两个层面都实测过：**数据层 27 项断言**（临时控制台项目直接编译真实 `CourseRepository.cs`，在真实
`Microsoft.Data.Sqlite` 上跑）+ **UI 层运行时检查**（构造真实 `Form1`，检查控件布局与行为）。

数据层：

- 首次调用自动建库建表 + 灌 10 条种子；`Count()` 一致
- `PRAGMA journal_mode` 返回 `wal`，`busy_timeout` 生效
- `idx_course_name` 索引已建
- `Insert` 返回正确自增 ID
- **空白 Remark 存成 NULL 而非 `''`**（空值语义统一）
- **`Update` 传 `Remark = null` 不崩**，读出为空串
- `QueryByName('数学')` / `('%')` / `('_')` 行为正确，通配符按字面匹配
- `GetById` 未命中返回 null
- `DeleteMany`：3 条删 3 条；重复删返回 0；同一 ID 传 3 次只删 1 条；空列表/null 返回 0
- **一次删 1200 条**（跨 3 个 500 批次）全部成功，计数正确
- 校验：空名称 / null 实体 / `Update` 的 ID=0 各自抛对应异常

UI 层：

- 表格与状态栏不重叠（`grid.Bottom <= status.Top`）
- 4 列标题、`FillWeight`、`0.##` 格式、行头隐藏、斑马纹均生效
- **重载后选中行保持**（选中第 5 行 → 重新加载 → 仍在索引 4，ID=5）
- 状态栏文案正确：「共 10 条」/「当前 1 条 / 共 10 条」
- 空结果时修改/删除按钮变灰
- 两个窗体都渲染成 PNG 目视确认布局

学分输入解析（新旧逻辑逐项对比）：

| 输入 | 旧逻辑 | 新逻辑 |
|---|---|---|
| 空 | 拒绝 | 通过，按 0 |
| `2,5` | **静默变 25** | 拒绝 |
| `NaN` / `∞` | **通过，写库成脏数据** | 拒绝 |
| `2.5` / `3` / `1e3` | 通过 | 通过（`1e3` → 1000） |

## 已知限制

- 表名 `course`、列名 `ID/Name/Credit/Remark` 沿用原 Access 版本，未做通用化改造。
  想做成任意表都能增删改查，需要另外加元数据读取（列名/类型/主键）和动态 SQL 生成。
- `LIKE '%关键词%'` 无法走索引（前缀通配符天然用不上 B-Tree）。数据量大时（10 万行以上）
  需改用 FTS5 全文索引；`idx_course_name` 对等值查询和 `LIKE '前缀%'` 才有效。
- 单机文件库。已开 WAL + `busy_timeout`，多进程读没问题、偶尔并发写也能排队等；
  但真要多人高频写，还是换 SQL Server / MySQL。
- 界面没做 DPI 缩放适配（`AutoScaleMode.Font` 够用），高分屏若嫌小可改 `app.manifest` 的 dpiAware。
