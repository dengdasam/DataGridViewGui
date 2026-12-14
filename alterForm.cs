using System;
using System.Globalization;
using System.Windows.Forms;

namespace DataGridView
{
    public partial class alterForm : Form
    {
        /// <summary>true = 新增模式，false = 修改模式</summary>
        private readonly bool _isNew;
        private readonly long _id;

        /// <summary>
        /// 新增模式：ID 由数据库自增生成，这里不需要传。
        /// </summary>
        public alterForm()
        {
            InitializeComponent();
            _isNew = true;
            _id = 0;
            InitForNew();
        }

        /// <summary>
        /// 修改模式：带出当前行数据。
        /// </summary>
        public alterForm(Course course)
        {
            InitializeComponent();
            if (course == null) throw new ArgumentNullException(nameof(course));

            _isNew = false;
            _id = course.ID;

            textBox1.Text = course.ID.ToString(CultureInfo.InvariantCulture);
            textBox2.Text = course.Name;
            textBox3.Text = course.Credit.ToString("0.##", CultureInfo.InvariantCulture);
            textBox4.Text = course.Remark;

            Text = "修改课程（编号 " + course.ID + "）";
        }

        private void InitForNew()
        {
            textBox1.Text = "（保存后自动生成）";
            textBox1.ReadOnly = true;
            textBox1.ForeColor = System.Drawing.SystemColors.GrayText;
            textBox2.Clear();
            textBox3.Text = "0";
            textBox4.Clear();
            Text = "新增课程";
            ActiveControl = textBox2;
        }

        private void BtnOk_Click(object sender, EventArgs e)
        {
            // 1. 前端校验
            string name = textBox2.Text.Trim();
            if (string.IsNullOrEmpty(name))
            {
                Warn("课程名称不能为空。", textBox2);
                return;
            }

            // 学分：空输入按 0 处理（新增时常见），非空则必须是合法数字
            string creditText = textBox3.Text.Trim();
            double credit = 0d;
            if (creditText.Length > 0)
            {
                // 关键：不能用默认的 double.TryParse。
                //   a) 默认 NumberStyles 允许千分位，用户输 "2,5" 会被解析成 25 而不是报错；
                //   b) 默认还接受 NaN / ∞ / 1e3 这种，存进库就是脏数据。
                // 用 NumberStyles.Float 只放行符号/小数/指数，且固定 InvariantCulture，
                // 彻底避开中文区域把 "." 当小数的隐式行为差异。
                if (!double.TryParse(creditText, NumberStyles.Float, CultureInfo.InvariantCulture, out credit)
                    || double.IsNaN(credit) || double.IsInfinity(credit))
                {
                    Warn("学分必须填数字，例如 3 或 2.5。", textBox3);
                    return;
                }
                if (credit < 0)
                {
                    Warn("学分不能是负数。", textBox3);
                    return;
                }
            }

            var course = new Course
            {
                ID = _id,
                Name = name,
                Credit = credit,
                Remark = textBox4.Text.Trim()
            };

            // 2. 落库
            try
            {
                if (_isNew)
                {
                    long newId = CourseRepository.Insert(course);
                    MessageBox.Show("新增成功，编号 " + newId + "。", "提示",
                                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    int affected = CourseRepository.Update(course);
                    if (affected == 0)
                    {
                        MessageBox.Show("修改失败：编号 " + _id + " 的记录已不存在（可能被其他窗口删除了）。",
                                        "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    MessageBox.Show("修改成功。", "提示",
                                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show((_isNew ? "新增失败！" : "修改失败！") + "\n" + ex.Message,
                                "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 统一的提示 + 聚焦处理，省掉到处重复的 Focus/SelectAll。
        /// </summary>
        private void Warn(string message, TextBox focusTarget)
        {
            MessageBox.Show(message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (focusTarget != null)
            {
                focusTarget.Focus();
                focusTarget.SelectAll();
            }
        }

        private void BtnCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }
}
