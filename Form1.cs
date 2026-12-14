using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DataGridView
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            try
            {
                // 首次启动自动建库建表（SQLite 无需安装驱动，也不需要预先放库文件）
                CourseRepository.EnsureDatabase();
                QueryAllCourse();
            }
            catch (Exception ex)
            {
                MessageBox.Show("数据库初始化失败！\n" + ex.Message +
                                "\n\n库文件路径：" + CourseRepository.DatabaseFile,
                                "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ===================== 查询 =====================

        private void QueryAllCourse()
        {
            LoadData(null);
        }

        /// <summary>
        /// 统一的加载入口：keyword 为 null 查全部，否则按名称模糊查。
        /// 原来两个方法各写一遍 OleDb 连接，现在收敛到数据访问层。
        /// </summary>
        private void LoadData(string keyword)
        {
            try
            {
                DataTable dt = string.IsNullOrWhiteSpace(keyword)
                    ? CourseRepository.QueryAll()
                    : CourseRepository.QueryByName(keyword);

                dataGridView1.DataSource = dt;
                FormatGrid();
            }
            catch (Exception ex)
            {
                MessageBox.Show("查询出现错误！\n" + ex.Message,
                                "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 表格外观与列标题。
        /// 用按列名取值而不是 Columns[0..3] 索引，这样即使以后 SELECT 换了列顺序也不会错位。
        /// </summary>
        private void FormatGrid()
        {
            if (dataGridView1.Columns.Count == 0) return;

            var titles = new Dictionary<string, string>
            {
                { "ID",     "编号" },
                { "Name",   "课程名称" },
                { "Credit", "学分" },
                { "Remark", "备注" }
            };

            foreach (DataGridViewColumn col in dataGridView1.Columns)
            {
                if (titles.ContainsKey(col.Name))
                {
                    col.HeaderText = titles[col.Name];
                }
                col.ReadOnly = true;
            }

            if (dataGridView1.Columns.Contains("ID"))
            {
                dataGridView1.Columns["ID"].Width = 70;
            }
            if (dataGridView1.Columns.Contains("Credit"))
            {
                dataGridView1.Columns["Credit"].Width = 80;
                dataGridView1.Columns["Credit"].DefaultCellStyle.Alignment =
                    DataGridViewContentAlignment.MiddleRight;
            }

            dataGridView1.ReadOnly = true;
            dataGridView1.AllowUserToAddRows = false;      // 新增走按钮，不在表格里直接敲
            dataGridView1.AllowUserToDeleteRows = false;
            dataGridView1.BackgroundColor = Color.PaleTurquoise;
            dataGridView1.MultiSelect = true;
            dataGridView1.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dataGridView1.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            // 学分列填满剩余宽度时，别把 ID 拉太宽
            if (dataGridView1.Columns.Contains("Remark"))
            {
                dataGridView1.Columns["Remark"].MinimumWidth = 160;
            }
        }

        private void Btn1Search_Click(object sender, EventArgs e)
        {
            LoadData(textBox1.Text.Trim());
        }

        /// <summary>
        /// 刷新：清空搜索框并重新查全部。
        /// </summary>
        private void BtnRefresh_Click(object sender, EventArgs e)
        {
            textBox1.Clear();
            QueryAllCourse();
        }

        // ===================== 增（Create） =====================

        private void BtnAdd_Click(object sender, EventArgs e)
        {
            // 复用 alterForm 做新增：ID 传 0 表示新增模式
            using (var f = new alterForm())
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    LoadData(textBox1.Text.Trim());
                }
            }
        }

        // ===================== 改（Update） =====================

        private void BtnAlter_Click(object sender, EventArgs e)
        {
            Course selected = GetSelectedCourse();
            if (selected == null)
            {
                MessageBox.Show("请先在表格中选中一行。", "提示",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var f = new alterForm(selected))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    LoadData(textBox1.Text.Trim());
                }
            }
        }

        // ===================== 删（Delete） =====================

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            List<long> ids = GetSelectedIds();
            if (ids.Count == 0)
            {
                MessageBox.Show("请先在表格中选中要删除的行。", "提示",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string tip = ids.Count == 1
                ? "确定删除编号 " + ids[0] + " 这条课程吗？"
                : "确定删除选中的 " + ids.Count + " 条课程吗？";

            if (MessageBox.Show(tip, "确认删除", MessageBoxButtons.OKCancel,
                                MessageBoxIcon.Warning) != DialogResult.OK)
            {
                return;
            }

            try
            {
                int affected = CourseRepository.DeleteMany(ids);
                MessageBox.Show("删除成功，共 " + affected + " 条。", "提示",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadData(textBox1.Text.Trim());
            }
            catch (Exception ex)
            {
                MessageBox.Show("删除失败！\n" + ex.Message,
                                "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ===================== 辅助 =====================

        /// <summary>
        /// 取当前选中行对应的实体。未选中返回 null。
        /// 直接从 DataRowView 取，不依赖 Cells[0].Value 的字符串往返转换。
        /// </summary>
        private Course GetSelectedCourse()
        {
            if (dataGridView1.CurrentRow == null) return null;

            var view = dataGridView1.CurrentRow.DataBoundItem as DataRowView;
            if (view == null) return null;

            return new Course
            {
                ID = Convert.ToInt64(view["ID"]),
                Name = Convert.ToString(view["Name"]),
                Credit = view["Credit"] == DBNull.Value ? 0d : Convert.ToDouble(view["Credit"]),
                Remark = view["Remark"] == DBNull.Value ? string.Empty : Convert.ToString(view["Remark"])
            };
        }

        /// <summary>
        /// 取所有选中行的 ID（支持多选批量删）。
        /// </summary>
        private List<long> GetSelectedIds()
        {
            var ids = new List<long>();
            foreach (DataGridViewRow row in dataGridView1.SelectedRows)
            {
                var view = row.DataBoundItem as DataRowView;
                if (view != null && view["ID"] != DBNull.Value)
                {
                    ids.Add(Convert.ToInt64(view["ID"]));
                }
            }

            // SelectedRows 在 FullRowSelect + 单选时可能为空但 CurrentRow 有值，兜底
            if (ids.Count == 0)
            {
                var view = dataGridView1.CurrentRow == null
                    ? null
                    : dataGridView1.CurrentRow.DataBoundItem as DataRowView;
                if (view != null && view["ID"] != DBNull.Value)
                {
                    ids.Add(Convert.ToInt64(view["ID"]));
                }
            }

            return ids.Distinct().ToList();
        }
    }
}
