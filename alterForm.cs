using System;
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
            if (course == null) throw new ArgumentNullException("course");

            _isNew = false;
            _id = course.ID;

            textBox1.Text = course.ID.ToString();
            textBox2.Text = course.Name;
            textBox3.Text = course.Credit.ToString("0.##");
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
                MessageBox.Show("课程名称不能为空。", "提示",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                textBox2.Focus();
                return;
            }

            double credit;
            if (!double.TryParse(textBox3.Text.Trim(), out credit))
            {
                MessageBox.Show("学分必须填数字，例如 3 或 2.5。", "提示",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                textBox3.Focus();
                textBox3.SelectAll();
                return;
            }

            if (credit < 0)
            {
                MessageBox.Show("学分不能是负数。", "提示",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                textBox3.Focus();
                return;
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

        private void BtnCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }
}
