using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.IO;
using System.Text;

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
    /// SQLite 数据访问层。
    ///
    /// 设计要点：
    /// 1. 库文件路径由 DatabaseFile 统一给出，不再写死相对路径（原项目 @"..\..\Database\Test.accdb"
    ///    在 bin\Debug 下运行时实际指向 bin\..\..\ = 项目根往上一级，很容易找不到文件）。
    /// 2. 全部使用参数化 SQL（@参数），不用 string.Format 拼 SQL。
    ///    原项目的 "delete from course where ID={0}" 和 "where Name like '%{0}%'"
    ///    既有 SQL 注入风险，也会在名称含单引号时直接报错。
    /// 3. 每个方法自立连接（using），不做长连接。桌面单机应用下最稳。
    /// </summary>
    public static class CourseRepository
    {
        /// <summary>
        /// 库文件路径。优先级：
        ///   1. App.config 的 SqliteFile（绝对路径，换库只改配置）
        ///   2. 程序目录\Database\Test.db
        ///   3. 往上两级 \Database\Test.db（兼容 bin\Debug 调试运行）
        /// </summary>
        public static string DatabaseFile
        {
            get
            {
                // 1. 配置优先
                string configured = System.Configuration.ConfigurationManager
                    .AppSettings["SqliteFile"];
                if (!string.IsNullOrWhiteSpace(configured))
                {
                    return Path.GetFullPath(configured.Trim());
                }

                string baseDir = AppDomain.CurrentDomain.BaseDirectory;

                // 2/3. 候选路径：程序目录 → 上两级（bin\Debug → bin → 项目根）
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
        /// 连接字符串。FailIfMissing=False 允许库文件不存在时自动创建。
        /// </summary>
        public static string ConnectionString
        {
            get
            {
                return new SQLiteConnectionStringBuilder
                {
                    DataSource = DatabaseFile,
                    Version = 3,
                    FailIfMissing = false,
                    ForeignKeys = true,
                    JournalMode = SQLiteJournalModeEnum.Delete
                }.ToString();
            }
        }

        /// <summary>
        /// 确保库和表存在。首次运行时自动建表并灌入初始数据。
        /// 这是替代原 Access 文件"随项目一起提交"的做法，SQLite 更适合程序自愈。
        /// </summary>
        public static void EnsureDatabase()
        {
            string file = DatabaseFile;
            string dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            using (var conn = new SQLiteConnection(ConnectionString))
            {
                conn.Open();

                // 表不存在则建
                const string createSql = @"
                    CREATE TABLE IF NOT EXISTS course (
                        ID     INTEGER PRIMARY KEY AUTOINCREMENT,
                        Name   TEXT    NOT NULL,
                        Credit REAL    NOT NULL DEFAULT 0,
                        Remark TEXT
                    );";
                using (var cmd = new SQLiteCommand(createSql, conn))
                {
                    cmd.ExecuteNonQuery();
                }

                // 空表则灌初始数据（让新克隆仓库的人启动就有内容可点）
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM course", conn))
                {
                    long count = Convert.ToInt64(cmd.ExecuteScalar());
                    if (count == 0)
                    {
                        InsertSeedData(conn);
                    }
                }
            }
        }

        private static void InsertSeedData(SQLiteConnection conn)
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

            const string sql = "INSERT INTO course (Name, Credit, Remark) VALUES (@Name, @Credit, @Remark)";
            using (var tran = conn.BeginTransaction())
            using (var cmd = new SQLiteCommand(sql, conn, tran))
            {
                cmd.Parameters.Add(new SQLiteParameter("@Name"));
                cmd.Parameters.Add(new SQLiteParameter("@Credit"));
                cmd.Parameters.Add(new SQLiteParameter("@Remark"));

                foreach (object[] r in rows)
                {
                    cmd.Parameters["@Name"].Value = r[0];
                    cmd.Parameters["@Credit"].Value = r[1];
                    cmd.Parameters["@Remark"].Value = r[2] ?? (object)DBNull.Value;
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
            const string sql = "SELECT ID, Name, Credit, Remark FROM course ORDER BY ID";
            return Fill(sql, null);
        }

        /// <summary>
        /// 按课程名称模糊查询。keyword 为 null/空时等价于查全部。
        /// 用参数化拼接 %keyword%，而不是把用户输入塞进 SQL 文本。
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
                WHERE Name LIKE @Keyword ESCAPE '\'
                ORDER BY ID";

            // SQLite 中 LIKE 默认对 ASCII 大小写不敏感，对中文无影响。
            // 这里显式用 ESCAPE 处理用户输入里可能出现的 % 和 _（否则它们会被当通配符）
            string escaped = keyword.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
            var ps = new[]
            {
                new SQLiteParameter("@Keyword", "%" + escaped + "%")
            };
            return Fill(sql, ps);
        }

        /// <summary>
        /// 按 ID 取单条。找不到返回 null。
        /// </summary>
        public static Course GetById(long id)
        {
            const string sql = "SELECT ID, Name, Credit, Remark FROM course WHERE ID = @ID";
            using (var conn = new SQLiteConnection(ConnectionString))
            using (var cmd = new SQLiteCommand(sql, conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@ID", id));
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
        /// 新增课程，返回自增生成的 ID。插入后可以用它定位新行。
        /// </summary>
        public static long Insert(Course course)
        {
            if (course == null) throw new ArgumentNullException("course");
            if (string.IsNullOrWhiteSpace(course.Name)) throw new ArgumentException("课程名称不能为空", "course");

            const string sql = @"
                INSERT INTO course (Name, Credit, Remark)
                VALUES (@Name, @Credit, @Remark);
                SELECT last_insert_rowid();";

            using (var conn = new SQLiteConnection(ConnectionString))
            using (var cmd = new SQLiteCommand(sql, conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@Name", course.Name.Trim()));
                cmd.Parameters.Add(new SQLiteParameter("@Credit", course.Credit));
                cmd.Parameters.Add(new SQLiteParameter("@Remark",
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
            if (course == null) throw new ArgumentNullException("course");
            if (course.ID <= 0) throw new ArgumentException("更新时必须提供有效 ID", "course");
            if (string.IsNullOrWhiteSpace(course.Name)) throw new ArgumentException("课程名称不能为空", "course");

            const string sql = @"
                UPDATE course
                   SET Name   = @Name,
                       Credit = @Credit,
                       Remark = @Remark
                 WHERE ID = @ID";

            using (var conn = new SQLiteConnection(ConnectionString))
            using (var cmd = new SQLiteCommand(sql, conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@Name", course.Name.Trim()));
                cmd.Parameters.Add(new SQLiteParameter("@Credit", course.Credit));
                cmd.Parameters.Add(new SQLiteParameter("@Remark",
                    string.IsNullOrWhiteSpace(course.Remark) ? (object)DBNull.Value : course.Remark.Trim()));
                cmd.Parameters.Add(new SQLiteParameter("@ID", course.ID));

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
            const string sql = "DELETE FROM course WHERE ID = @ID";
            using (var conn = new SQLiteConnection(ConnectionString))
            using (var cmd = new SQLiteCommand(sql, conn))
            {
                cmd.Parameters.Add(new SQLiteParameter("@ID", id));
                conn.Open();
                return cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// 批量删除（DataGridView 支持多选，一次删多行）。
        /// 用事务包住，避免删一半失败。
        /// </summary>
        public static int DeleteMany(IEnumerable<long> ids)
        {
            if (ids == null) return 0;

            const string sql = "DELETE FROM course WHERE ID = @ID";
            int total = 0;

            using (var conn = new SQLiteConnection(ConnectionString))
            {
                conn.Open();
                using (var tran = conn.BeginTransaction())
                using (var cmd = new SQLiteCommand(sql, conn, tran))
                {
                    cmd.Parameters.Add(new SQLiteParameter("@ID"));
                    foreach (long id in ids)
                    {
                        cmd.Parameters["@ID"].Value = id;
                        total += cmd.ExecuteNonQuery();
                    }
                    tran.Commit();
                }
            }
            return total;
        }

        // ===================== 内部工具 =====================

        /// <summary>
        /// 通用查询，返回 DataTable。
        /// 用 SQLiteDataAdapter.Fill 而不是 SQLiteDataReader，是为了让 DataGridView
        /// 能直接绑定（DataTable 支持排序/列宽持久化）。这里不涉及 DataAdapter 的回写，
        /// 增删改全部走独立的参数化 SQL。
        /// </summary>
        private static DataTable Fill(string sql, SQLiteParameter[] parameters)
        {
            var dt = new DataTable();
            using (var conn = new SQLiteConnection(ConnectionString))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand(sql, conn))
                {
                    if (parameters != null && parameters.Length > 0)
                    {
                        // 参数对象不能跨命令复用，这里逐个新建副本
                        foreach (SQLiteParameter p in parameters)
                        {
                            cmd.Parameters.Add(new SQLiteParameter(p.ParameterName, p.Value));
                        }
                    }

                    using (var adapter = new SQLiteDataAdapter(cmd))
                    {
                        // 关闭 DataAdapter 的隐式命令生成，避免它对无主键结果集推断失败时报错
                        adapter.MissingSchemaAction = MissingSchemaAction.AddWithKey;
                        adapter.Fill(dt);
                    }
                }
            }
            return dt;
        }
    }
}
