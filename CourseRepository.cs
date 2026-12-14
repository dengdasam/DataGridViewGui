using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using Microsoft.Data.Sqlite;

namespace DataGridView
{
    /// <summary>
    /// 课程实体。对应 course 表四列，避免到处传 string[] 出错。
    /// </summary>
    public class Course
    {
        public long ID { get; set; }
        public string Name { get; set; }
        public double Credit { get; set; }
        public string Remark { get; set; }

        public Course() { }

        public Course(long id, string name, double credit, string remark)
        {
            ID = id;
            Name = name;
            Credit = credit;
            Remark = remark;
        }
    }

    /// <summary>
    /// SQLite 数据访问层（.NET 10 + Microsoft.Data.Sqlite）。
    ///
    /// 设计要点：
    /// 1. 库文件路径由 DatabaseFile 统一给出，不写死相对路径。
    /// 2. 全部参数化 SQL（$参数），不用字符串拼接，杜绝注入与引号报错。
    /// 3. 每个方法自立连接（using），桌面单机应用最稳。
    /// 4. 相比旧版 System.Data.SQLite，Microsoft.Data.Sqlite 不用管
    ///    SQLite.Interop.dll 的 x86/x64 复制问题，NuGet 已处理原生依赖。
    /// </summary>
    public static class CourseRepository
    {
        /// <summary>
        /// 建库建表只做一次的标记。0=未做，1=已做（Interlocked 保证并发安全）。
        /// 这样即使调用方忘了先调 EnsureDatabase，任何读写入口也不会报 no such table。
        /// </summary>
        private static int _initialized;

        /// <summary>
        /// 幂等初始化入口：已初始化过就直接返回，否则建库建表。
        /// </summary>
        private static void EnsureInitialized()
        {
            if (System.Threading.Interlocked.CompareExchange(ref _initialized, 1, 0) == 0)
            {
                try
                {
                    EnsureDatabase();
                }
                catch
                {
                    // 初始化失败要回滚标记，否则后续调用会误以为表已就绪
                    System.Threading.Volatile.Write(ref _initialized, 0);
                    throw;
                }
            }
        }

        /// <summary>
        /// 库文件路径。优先级：
        ///   1. 环境变量 WMS_SQLITE_FILE（绝对路径，换库不改代码）
        ///   2. 程序目录\Database\Test.db
        ///   3. 往上两级 \Database\Test.db（兼容 dotnet run 从 bin\Debug 启动）
        /// </summary>
        public static string DatabaseFile
        {
            get
            {
                string configured = Environment.GetEnvironmentVariable("WMS_SQLITE_FILE");
                if (!string.IsNullOrWhiteSpace(configured))
                {
                    return Path.GetFullPath(configured.Trim());
                }

                string baseDir = AppContext.BaseDirectory;

                string[] candidates =
                {
                    Path.Combine(baseDir, "Database", "Test.db"),
                    Path.Combine(baseDir, @"..\..\Database\Test.db"),
                    Path.Combine(baseDir, @"..\..\..\Database\Test.db")
                };

                foreach (string p in candidates)
                {
                    string full = Path.GetFullPath(p);
                    if (File.Exists(full)) return full;
                }

                // 都不存在时返回程序目录下的路径，让 EnsureDatabase 在那里建库
                return Path.GetFullPath(candidates[0]);
            }
        }

        /// <summary>
        /// 连接字符串。Mode=ReadWriteCreate 允许库文件不存在时自动创建。
        /// </summary>
        public static string ConnectionString
        {
            get
            {
                return new SqliteConnectionStringBuilder
                {
                    DataSource = DatabaseFile,
                    Mode = SqliteOpenMode.ReadWriteCreate,
                    Cache = SqliteCacheMode.Shared,
                    ForeignKeys = true
                }.ToString();
            }
        }

        /// <summary>
        /// 确保库和表存在。首次运行时自动建表并灌入初始数据。
        /// </summary>
        public static void EnsureDatabase()
        {
            string file = DatabaseFile;            string dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            using (var conn = new SqliteConnection(ConnectionString))
            {
                conn.Open();

                const string createSql = @"
                    CREATE TABLE IF NOT EXISTS course (
                        ID     INTEGER PRIMARY KEY AUTOINCREMENT,
                        Name   TEXT    NOT NULL,
                        Credit REAL    NOT NULL DEFAULT 0,
                        Remark TEXT
                    );";
                using (var cmd = new SqliteCommand(createSql, conn))
                {
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SqliteCommand("SELECT COUNT(*) FROM course", conn))
                {
                    long count = Convert.ToInt64(cmd.ExecuteScalar());
                    if (count == 0)
                    {
                        InsertSeedData(conn);
                    }
                }
            }
        }

        private static void InsertSeedData(SqliteConnection conn)
        {
            var rows = new[]
            {
                new object[] { "高等数学",         4.0, "理工科基础课" },
                new object[] { "线性代数",         3.0, "矩阵与向量空间" },
                new object[] { "概率论与数理统计", 3.5, "含实验课时" },
                new object[] { "大学英语",         2.0, "四级备考重点" },
                new object[] { "数据库原理",       4.0, "SQL 与关系代数" },
                new object[] { "操作系统",         4.0, "进程/内存/文件系统" },
                new object[] { "计算机网络",       3.0, "TCP/IP 协议栈" },
                new object[] { "数据结构",         4.0, "C# 实现版" },
                new object[] { "软件工程",         2.5, "含课程设计" },
                new object[] { "体育",             1.0, null }
            };

            const string sql = "INSERT INTO course (Name, Credit, Remark) VALUES ($name, $credit, $remark)";
            using (var tran = conn.BeginTransaction())
            using (var cmd = new SqliteCommand(sql, conn, tran))
            {
                cmd.Parameters.Add(new SqliteParameter("$name", SqliteType.Text));
                cmd.Parameters.Add(new SqliteParameter("$credit", SqliteType.Real));
                cmd.Parameters.Add(new SqliteParameter("$remark", SqliteType.Text));

                foreach (object[] r in rows)
                {
                    cmd.Parameters["$name"].Value = r[0];
                    cmd.Parameters["$credit"].Value = r[1];
                    cmd.Parameters["$remark"].Value = r[2] ?? (object)DBNull.Value;
                    cmd.ExecuteNonQuery();
                }
                tran.Commit();
            }
        }

        // ===================== 查（Read） =====================

        /// <summary>
        /// 查全部课程。返回 DataTable 直接给 DataGridView 用。
        /// </summary>
        public static DataTable QueryAll()
        {
            EnsureInitialized();
            const string sql = "SELECT ID, Name, Credit, Remark FROM course ORDER BY ID";
            return Fill(sql, null);
        }

        /// <summary>
        /// 按课程名称模糊查询。keyword 为 null/空时等价于查全部。
        /// </summary>
        public static DataTable QueryByName(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
            {
                return QueryAll();
            }

            const string sql = @"
                SELECT ID, Name, Credit, Remark
                FROM course
                WHERE Name LIKE $keyword ESCAPE '\'
                ORDER BY ID";

            // 显式转义 % 和 _，避免用户输入被当通配符
            string escaped = keyword.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
            var ps = new[]
            {
                new SqliteParameter("$keyword", "%" + escaped + "%")
            };
            return Fill(sql, ps);
        }

        /// <summary>
        /// 按 ID 取单条。找不到返回 null。
        /// </summary>
        public static Course GetById(long id)
        {
            EnsureInitialized();
            const string sql = "SELECT ID, Name, Credit, Remark FROM course WHERE ID = $id";
            using (var conn = new SqliteConnection(ConnectionString))
            using (var cmd = new SqliteCommand(sql, conn))
            {
                cmd.Parameters.Add(new SqliteParameter("$id", id));
                conn.Open();
                using (var reader = cmd.ExecuteReader())
                {
                    if (!reader.Read()) return null;
                    return new Course(
                        reader.GetInt64(0),
                        reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                        reader.IsDBNull(2) ? 0d : reader.GetDouble(2),
                        reader.IsDBNull(3) ? string.Empty : reader.GetString(3)
                    );
                }
            }
        }

        // ===================== 增（Create） =====================

        /// <summary>
        /// 新增课程，返回自增生成的 ID。
        /// </summary>
        public static long Insert(Course course)
        {
            if (course == null) throw new ArgumentNullException(nameof(course));
            if (string.IsNullOrWhiteSpace(course.Name)) throw new ArgumentException("课程名称不能为空", nameof(course));

            EnsureInitialized();

            const string sql = @"
                INSERT INTO course (Name, Credit, Remark)
                VALUES ($name, $credit, $remark);
                SELECT last_insert_rowid();";

            using (var conn = new SqliteConnection(ConnectionString))
            using (var cmd = new SqliteCommand(sql, conn))
            {
                cmd.Parameters.Add(new SqliteParameter("$name", course.Name.Trim()));
                cmd.Parameters.Add(new SqliteParameter("$credit", course.Credit));
                cmd.Parameters.Add(new SqliteParameter("$remark",
                    string.IsNullOrWhiteSpace(course.Remark) ? (object)DBNull.Value : course.Remark.Trim()));

                conn.Open();
                object result = cmd.ExecuteScalar();
                return Convert.ToInt64(result);
            }
        }

        // ===================== 改（Update） =====================

        /// <summary>
        /// 按 ID 更新。返回受影响行数，0 表示 ID 不存在。
        /// </summary>
        public static int Update(Course course)
        {
            if (course == null) throw new ArgumentNullException(nameof(course));
            if (course.ID <= 0) throw new ArgumentException("更新时必须提供有效 ID", nameof(course));
            if (string.IsNullOrWhiteSpace(course.Name)) throw new ArgumentException("课程名称不能为空", nameof(course));

            EnsureInitialized();

            const string sql = @"
                UPDATE course
                   SET Name   = $name,
                       Credit = $credit,
                       Remark = $remark
                 WHERE ID = $id";

            using (var conn = new SqliteConnection(ConnectionString))
            using (var cmd = new SqliteCommand(sql, conn))
            {
                cmd.Parameters.Add(new SqliteParameter("$name", course.Name.Trim()));
                cmd.Parameters.Add(new SqliteParameter("$credit", course.Credit));
                cmd.Parameters.Add(new SqliteParameter("$remark",
                    string.IsNullOrWhiteSpace(course.Remark) ? (object)DBNull.Value : course.Remark.Trim()));
                cmd.Parameters.Add(new SqliteParameter("$id", course.ID));

                conn.Open();
                return cmd.ExecuteNonQuery();
            }
        }

        // ===================== 删（Delete） =====================

        /// <summary>
        /// 按 ID 删除。返回受影响行数，0 表示 ID 不存在。
        /// </summary>
        public static int Delete(long id)
        {
            EnsureInitialized();
            const string sql = "DELETE FROM course WHERE ID = $id";
            using (var conn = new SqliteConnection(ConnectionString))
            using (var cmd = new SqliteCommand(sql, conn))
            {
                cmd.Parameters.Add(new SqliteParameter("$id", id));
                conn.Open();
                return cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// 批量删除（DataGridView 支持多选，一次删多行）。事务包裹，避免删一半失败。
        /// </summary>
        public static int DeleteMany(IEnumerable<long> ids)
        {
            if (ids == null) return 0;
            EnsureInitialized();

            const string sql = "DELETE FROM course WHERE ID = $id";
            int total = 0;

            using (var conn = new SqliteConnection(ConnectionString))
            {
                conn.Open();
                using (var tran = conn.BeginTransaction())
                using (var cmd = new SqliteCommand(sql, conn, tran))
                {
                    cmd.Parameters.Add(new SqliteParameter("$id", SqliteType.Integer));
                    foreach (long id in ids)
                    {
                        cmd.Parameters["$id"].Value = id;
                        total += cmd.ExecuteNonQuery();
                    }
                    tran.Commit();
                }
            }
            return total;
        }

        // ===================== 内部工具 =====================

        /// <summary>
        /// 通用查询，手工把 reader 读进 DataTable。
        /// Microsoft.Data.Sqlite 不提供 SqliteDataAdapter，手工填充反而更可控：
        /// 列名、列类型、DBNull 处理都明确，也不会有主键推断失败的问题。
        /// </summary>
        private static DataTable Fill(string sql, SqliteParameter[] parameters)
        {
            var dt = new DataTable();

            using (var conn = new SqliteConnection(ConnectionString))
            using (var cmd = new SqliteCommand(sql, conn))
            {
                if (parameters != null && parameters.Length > 0)
                {
                    foreach (SqliteParameter p in parameters)
                    {
                        cmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));
                    }
                }

                conn.Open();
                using (var reader = cmd.ExecuteReader())
                {
                    // 按结果集建列（保留 SQL 里的顺序）
                    for (int i = 0; i < reader.FieldCount; i++)
                    {
                        string colName = reader.GetName(i);
                        Type colType = reader.GetFieldType(i) ?? typeof(object);
                        if (dt.Columns.Contains(colName))
                        {
                            colName = colName + "_" + i;   // 防同名列冲突
                        }
                        dt.Columns.Add(colName, colType);
                    }

                    object[] values = new object[reader.FieldCount];
                    while (reader.Read())
                    {
                        reader.GetValues(values);
                        dt.Rows.Add(values);
                    }
                }
            }
            return dt;
        }
    }
}
