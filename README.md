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
```

## 代码结构

```
DataGridView.csproj    SDK 风格项目文件（32 行）
Program.cs             ApplicationConfiguration.Initialize() + Application.Run
CourseRepository.cs    数据访问层（唯一碰 SQL 的地方）
  ├─ Course              实体（ID/Name/Credit/Remark，Credit 为 double）
  ├─ DatabaseFile        库路径解析（环境变量 > 程序目录 > 上两级/三级）
  ├─ ConnectionString    SqliteConnectionStringBuilder：ReadWriteCreate + Shared + ForeignKeys
  ├─ EnsureDatabase()    建库建表 + 灌种子数据
  ├─ EnsureInitialized() 幂等包装，所有读写入口自动调用
  ├─ QueryAll()          查全部
  ├─ QueryByName(kw)     按名称模糊查（ESCAPE 转义 % 和 _）
  ├─ GetById(id)         按 ID 取单条，未找到返回 null
  ├─ Insert(course)      新增，返回 last_insert_rowid()
  ├─ Update(course)      按 ID 更新，返回受影响行数
  ├─ Delete(id)          按 ID 删除
  ├─ DeleteMany(ids)     批量删（事务）
  └─ Fill(sql, ps)       手工 DataReader → DataTable

Form1.cs / .Designer.cs       主窗体：列表 + 查询/刷新/新增/修改/删除
alterForm.cs / .Designer.cs   编辑窗体：新增和修改共用（ID=0 为新增）
Database/schema.sql           建表脚本（CopyToOutputDirectory=PreserveNewest）
                              Test.db 不入库，首次运行自动生成
```

## 已删除的旧文件

迁移到 SDK 风格后这些不再需要，已从仓库移除：

- `Properties/AssemblyInfo.cs` — SDK 项目自动生成程序集属性，保留会 CS0579 重复属性
- `packages.config` + `packages/` 目录 — 改用 `PackageReference`
- `App.config` — .NET 10 不自动加载，配置改环境变量
- `Properties/Settings.settings` + `Settings.Designer.cs` — 未使用

## 已验证

18 项集成验证全部通过（在 .NET 10 上真实跑 `Microsoft.Data.Sqlite`）：

- 首次调用自动建库建表 + 灌 10 条种子
- `Insert` 返回正确自增 ID（11/12/13/14）
- `QueryAll` / `QueryByName('')` 返回全部 14 行
- `QueryByName('数学')` 命中 2 行
- `QueryByName('%')` / `QueryByName('_')` 只匹配字面字符，未当通配符
- `GetById` 命中 / 未命中返回 null
- `Update` 影响 1 行且值正确；不存在 ID 影响 0 行
- `DeleteMany([1,2,3])` 合计 3 行，事务提交
- `Delete` 影响 1 行；重复删影响 0 行
- 落盘持久化：新建连接仍能读到刚插入的数据

## 已知限制

- 表名 `course`、列名 `ID/Name/Credit/Remark` 沿用原 Access 版本，未做通用化改造。
  想做成任意表都能增删改查，需要另外加元数据读取（列名/类型/主键）和动态 SQL 生成。
- `LIKE '%关键词%'` 无法走索引。数据量大时（10 万行以上）需改用 FTS5 全文索引。
- 单机文件库，不支持多进程并发写。多人同时用请换 SQL Server / MySQL。
