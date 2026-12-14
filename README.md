# DataGridViewGui（SQLite 版）

WinForms + DataGridView 的增删改查示例。

原版用 **Access（`Test.accdb`）+ `OleDb`**，依赖 `Microsoft.ACE.OLEDB.16.0` 驱动，
换机器经常报“未在本地计算机上注册 Microsoft.ACE.OLEDB.16.0 提供程序”。
现已整体迁移到 **SQLite + `System.Data.SQLite`**：零安装、单文件库、可随程序携带。

## 改了什么

| 项 | 改前 | 改后 |
|---|---|---|
| 数据库 | `Test.accdb`（Access） | `Database/Test.db`（SQLite 3） |
| 驱动 | `OleDbConnection` + ACE.OLEDB.16.0 | `SQLiteConnection` + System.Data.SQLite |
| 连接串 | 硬编码相对路径 `@"..\..\Database\Test.accdb"` | 配置 + 自动寻址（见下） |
| SQL 写法 | `string.Format` 拼接 | 全部参数化 `@参数` |
| 功能 | 查 / 改 / 删 | **查 / 增 / 改 / 删 / 刷新**（新增了增加功能） |
| 代码结构 | SQL 散落在各窗体事件里 | 收敛到 `CourseRepository` 数据访问层 |

### 顺手修掉的坑

1. **SQL 注入**：原来的 `"delete from course where ID={0}"` 和 `"where Name like '%{0}%'"`
   直接把用户输入拼进 SQL。现在全部走参数。
2. **单引号崩**：原代码里课程名一含 `'` 就报语法错误。参数化后彻底解决。
3. **`LIKE` 通配符**：用户搜 `%` 或 `_` 时，原写法会把它们当通配符。现在用
   `ESCAPE '\'` 显式转义。
4. **相对路径失效**：`@"..\..\Database\Test.accdb"` 在 `bin\Debug` 下运行时，
   基准目录是 `bin\Debug`，往上一级是 `bin`，再上一级才是项目根——
   所以这个路径只在特定条件下能对上。改为多候选自动寻址。
5. **列名索引硬编码**：原 `Columns[0].HeaderText = "编号"` 依赖 SELECT 列顺序。
   现在按列名映射，改 SELECT 顺序不会串位。
6. **多选删除**：原来只删 `SelectedRows[0]`。现在支持多选批量删（事务包裹）。

## 运行

### 环境

- Visual Studio 2017 及以上 / .NET Framework 4.7.2
- 不需要安装 Access、不需要装任何数据库

### 步骤

```
1. 打开 DataGridView.sln
2. 右键解决方案 → "还原 NuGet 包"（首次必需，拉取 System.Data.SQLite）
3. F5 运行
```

首次启动会自动建库建表并灌入 10 条示例数据，**不需要预先准备 Database\Test.db**。

### 库文件在哪

按以下优先级查找（`CourseRepository.DatabaseFile`）：

1. `App.config` 中 `SqliteFile` 指定的绝对路径（留空则跳过）
2. 程序目录 `Database\Test.db`
3. 往上两级 `Database\Test.db`（兼容从 `bin\Debug` 调试运行）

想换库只改 `App.config`：

```xml
<appSettings>
  <add key="SqliteFile" value="D:\mydata\course.db" />
</appSettings>
```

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
CourseRepository.cs    数据访问层（唯一碰 SQL 的地方）
  ├─ Course            实体（ID/Name/Credit/Remark）
  ├─ EnsureDatabase()  首次运行建库建表 + 灌种子数据
  ├─ QueryAll()        查全部
  ├─ QueryByName(kw)   按名称模糊查（ESCAPE 转义）
  ├─ GetById(id)       按 ID 取单条
  ├─ Insert(course)    新增，返回自增 ID
  ├─ Update(course)    按 ID 更新，返回受影响行数
  ├─ Delete(id)        按 ID 删除
  └─ DeleteMany(ids)   批量删（事务）

Form1.cs / .Designer.cs       主窗体：列表 + 查询/刷新/新增/修改/删除
alterForm.cs / .Designer.cs   编辑窗体：新增和修改共用（ID=0 为新增）
```

## 已知限制

- 表名 `course`、列名 `ID/Name/Credit/Remark` 沿用原 Access 版本，未做通用化改造。
  如果想做成任意表都能增删改查，需要另外加元数据读取（列名/类型/主键）和动态 SQL 生成。
- `LIKE '%关键词%'` 无法走索引。数据量大时（10 万行以上）需要改用 FTS5 全文索引。
- 单机文件库，不支持多进程并发写。多人同时用请换 SQL Server / MySQL。
