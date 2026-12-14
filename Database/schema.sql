-- ============================================================
-- DataGridViewGui 示例库（SQLite）
-- 运行环境：.NET 10 + Microsoft.Data.Sqlite
-- 演进：Access(Test.accdb)+OleDb -> SQLite+System.Data.SQLite -> SQLite+Microsoft.Data.Sqlite
-- 表结构严格对齐原 course 表：ID / Name / Credit / Remark
--
-- 注意：本脚本仅作结构说明与手工重建用，程序启动时由
-- CourseRepository.EnsureDatabase() 用等价的 CREATE TABLE IF NOT EXISTS
-- 自动建表，不依赖本文件（本文件被复制到输出目录，但代码不读取它）。
-- ============================================================

DROP TABLE IF EXISTS course;

CREATE TABLE course (
    ID     INTEGER PRIMARY KEY AUTOINCREMENT,   -- 课程编号，自增主键
    Name   TEXT    NOT NULL,                    -- 课程名称
    Credit REAL    NOT NULL DEFAULT 0,          -- 学分
    Remark TEXT                                 -- 备注
);

-- 初始数据（10 条，方便验证分页/搜索/增删改）
INSERT INTO course (Name, Credit, Remark) VALUES
    ('高等数学',        4.0, '理工科基础课'),
    ('线性代数',        3.0, '矩阵与向量空间'),
    ('概率论与数理统计', 3.5, '含实验课时'),
    ('大学英语',        2.0, '四级备考重点'),
    ('数据库原理',      4.0, 'SQL 与关系代数'),
    ('操作系统',        4.0, '进程/内存/文件系统'),
    ('计算机网络',      3.0, 'TCP/IP 协议栈'),
    ('数据结构',        4.0, 'C# 实现版'),
    ('软件工程',        2.5, '含课程设计'),
    ('体育',            1.0, NULL);

-- 便于按名称模糊查询（LIKE '%x%' 用不上索引，但数据量小可忽略）
CREATE INDEX IF NOT EXISTS idx_course_name ON course(Name);
