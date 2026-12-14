using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace DataGridView
{
    public partial class Form1 : Form
    {
        /// <summary>
        /// 当前表格绑定的 DataTable。留着引用用于「保持选中行」和「空数据提示」。
        /// </summary>
        private DataTable _currentTable;

        /// <summary>
        /// 上一次成功加载时选中的 ID，重新加载后尽量选回去。
        /// </summary>
        private long _lastSelectedId;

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
                LoadData(null);
            }
            catch (Exception ex)
            {
                MessageBox.Show("数据库初始化失败！\n" + ex.Message +
                                "\n\n库文件路径：" + CourseRepository.DatabaseFile,
                                "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ===================== 查询 =====================

        /// <summary>
        /// 统一的加载入口：keyword 为 null/空查全部，否则按名称模糊查。
        /// 重新绑定前先记住选中 ID 和滚动位置，绑完再恢复——否则每查一次就跳回第一行。
        /// </summary>
        private void LoadData(string keyword)
        {
            // 记住当前状态（首次加载时这些值都为空/0，恢复逻辑会自动跳过）
            long keepId = GetSelectedId();
            if (keepId > 0) _lastSelectedId = keepId;
            int firstDisplayedRow = -1;
            if (dataGridView1.FirstDisplayedScrollingRowIndex > 0)
            {
                firstDisplayedRow = dataGridView1.FirstDisplayedScrollingRowIndex;
            }

            try
            {
                DataTable dt = string.IsNullOrWhiteSpace(keyword)
                    ? CourseRepository.QueryAll()
                    : CourseRepository.QueryByName(keyword);

                _currentTable = dt;
                dataGridView1.DataSource = dt;
                FormatGrid();
                RestoreSelection(firstDisplayedRow);
                UpdateStatus();
            }
            catch (Exception ex)
            {
                MessageBox.Show("查询出现错误！\n" + ex.Message,
                                "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 重新绑定后把选中行和滚动位置还原，找不到就停在首行。
        /// </summary>
        private void RestoreSelection(int firstDisplayedRow)
        {
            if (dataGridView1.Rows.Count == 0)
            {
                return;
            }

            long target = _lastSelectedId;
            if (target > 0 && TrySelectById(target))
            {
                // 命中上一次选中的行，滚动位置也尽量还原
                if (firstDisplayedRow > 0 && firstDisplayedRow < dataGridView1.Rows.Count)
                {
                    dataGridView1.FirstDisplayedScrollingRowIndex = firstDisplayedRow;
                }
                return;
            }

            // 没命中（记录被删或不在查询结果里）就选首行
            dataGridView1.ClearSelection();
            dataGridView1.Rows[0].Selected = true;
            dataGridView1.CurrentCell = dataGridView1.Rows[0].Cells[0];
            _lastSelectedId = GetSelectedId();
        }

        /// <summary>
        /// 按 ID 在表格里找行并选中。找不到返回 false。
        /// </summary>
        private bool TrySelectById(long id)
        {
            foreach (DataGridViewRow row in dataGridView1.Rows)
            {
                var view = row.DataBoundItem as DataRowView;
                if (view != null && view["ID"] != DBNull.Value
                    && Convert.ToInt64(view["ID"], CultureInfo.InvariantCulture) == id)
                {
                    dataGridView1.ClearSelection();
                    row.Selected = true;
                    dataGridView1.CurrentCell = row.Cells[0];
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 表格外观与列标题。
        /// 用按列名取值而不是 Columns[0..3] 索引，这样即使以后 SELECT 换了列顺序也不会错位。
        /// </summary>
        private void FormatGrid()
        {
            // 这些是"表格行为"设置，跟有没有列无关，放前面
            dataGridView1.ReadOnly = true;
            dataGridView1.AllowUserToAddRows = false;      // 新增走按钮，不在表格里直接敲
            dataGridView1.AllowUserToDeleteRows = false;
            dataGridView1.AllowUserToResizeRows = false;
            dataGridView1.MultiSelect = true;
            dataGridView1.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dataGridView1.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dataGridView1.BackgroundColor = SystemColors.Window;  // 不设的话空白区是 AppWorkspace 深灰
            dataGridView1.BorderStyle = BorderStyle.FixedSingle;
            dataGridView1.RowHeadersVisible = false;       // 行号列在这个场景没信息量

            // 斑马纹：奇数行浅底。注意要同时设 DefaultCellStyle.BackColor，
            // 否则部分主题下交替行色会被默认样式盖掉看不出效果。
            dataGridView1.RowsDefaultCellStyle.BackColor = SystemColors.Window;
            dataGridView1.AlternatingRowsDefaultCellStyle.BackColor = SystemColors.ControlLight;
            dataGridView1.EnableHeadersVisualStyles = false;
            dataGridView1.ColumnHeadersDefaultCellStyle.BackColor = SystemColors.Control;
            dataGridView1.ColumnHeadersDefaultCellStyle.Font =
                new Font(dataGridView1.Font, FontStyle.Bold);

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
                col.SortMode = DataGridViewColumnSortMode.Automatic;
            }

            if (dataGridView1.Columns.Contains("ID"))
            {
                dataGridView1.Columns["ID"].Width = 70;
                dataGridView1.Columns["ID"].FillWeight = 40;
            }
            if (dataGridView1.Columns.Contains("Name"))
            {
                dataGridView1.Columns["Name"].FillWeight = 150;
            }
            if (dataGridView1.Columns.Contains("Credit"))
            {
                dataGridView1.Columns["Credit"].Width = 80;
                dataGridView1.Columns["Credit"].FillWeight = 45;
                dataGridView1.Columns["Credit"].DefaultCellStyle.Alignment =
                    DataGridViewContentAlignment.MiddleRight;
                // 学分显示成 4 而不是 4.0，跟编辑框里的 0.## 保持一致
                dataGridView1.Columns["Credit"].DefaultCellStyle.Format = "0.##";
            }
            if (dataGridView1.Columns.Contains("Remark"))
            {
                dataGridView1.Columns["Remark"].MinimumWidth = 160;
                dataGridView1.Columns["Remark"].FillWeight = 200;
            }
        }

        /// <summary>
        /// 状态栏：当前结果条数 / 库里总条数 / 库文件路径。
        /// </summary>
        private void UpdateStatus()
        {
            int shown = _currentTable == null ? 0 : _currentTable.Rows.Count;
            long total;
            try
            {
                total = CourseRepository.Count();
            }
            catch
            {
                total = -1;    // 统计失败不该影响主流程
            }

            string shownText = shown == total || total < 0
                ? "共 " + shown + " 条"
                : "当前 " + shown + " 条 / 共 " + total + " 条";

            lblStatus.Text = shownText + "　|　" + CourseRepository.DatabaseFile;

            // 没数据时禁用修改/删除，少点一次"请先选中一行"的提示
            bool hasRows = shown > 0;
            btnAlter.Enabled = hasRows;
            btnDelete.Enabled = hasRows;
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
            _lastSelectedId = 0;      // 刷新视为重新开始，不恢复旧选中
            LoadData(null);
        }

        /// <summary>
        /// 搜索框回车 = 点查询。避免用户输完还得摸鼠标。
        /// </summary>
        private void TextBox1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;   // 别让回车发出系统提示音
                LoadData(textBox1.Text.Trim());
            }
        }

        // ===================== 增（Create） =====================

        private void BtnAdd_Click(object sender, EventArgs e)
        {
            // 复用 alterForm 做新增：ID 传 0 表示新增模式
            using (var f = new alterForm())
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    _lastSelectedId = 0;    // 新增后跳到新记录，不恢复旧选中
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

        /// <summary>
        /// 双击行 = 修改这一行。
        /// </summary>
        private void DataGridView1_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;      // 点的是表头
            BtnAlter_Click(sender, EventArgs.Empty);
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
                _lastSelectedId = 0;
                LoadData(textBox1.Text.Trim());
            }
            catch (Exception ex)
            {
                MessageBox.Show("删除失败！\n" + ex.Message,
                                "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// Delete 键删除选中行。表格是 ReadOnly 的，Ctrl+C 之类仍可用，
        /// 这里只拦单按 Delete，避免跟输入框冲突（焦点不在表格时不会触发）。
        /// </summary>
        private void DataGridView1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete && e.Modifiers == Keys.None)
            {
                e.Handled = true;
                BtnDelete_Click(sender, EventArgs.Empty);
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
                ID = Convert.ToInt64(view["ID"], CultureInfo.InvariantCulture),
                Name = Convert.ToString(view["Name"], CultureInfo.InvariantCulture),
                Credit = view["Credit"] == DBNull.Value
                    ? 0d
                    : Convert.ToDouble(view["Credit"], CultureInfo.InvariantCulture),
                Remark = view["Remark"] == DBNull.Value
                    ? string.Empty
                    : Convert.ToString(view["Remark"], CultureInfo.InvariantCulture)
            };
        }

        /// <summary>
        /// 当前选中行的 ID。没选中返回 0。
        /// </summary>
        private long GetSelectedId()
        {
            if (dataGridView1.CurrentRow == null) return 0;
            var view = dataGridView1.CurrentRow.DataBoundItem as DataRowView;
            if (view == null || view["ID"] == DBNull.Value) return 0;
            return Convert.ToInt64(view["ID"], CultureInfo.InvariantCulture);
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
                    long id = Convert.ToInt64(view["ID"], CultureInfo.InvariantCulture);
                    if (!ids.Contains(id)) ids.Add(id);
                }
            }

            // SelectedRows 在 FullRowSelect + 单选时可能为空但 CurrentRow 有值，兜底
            if (ids.Count == 0)
            {
                long id = GetSelectedId();
                if (id > 0) ids.Add(id);
            }

            return ids;
        }
    }
}
