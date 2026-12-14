using System;
using System.Windows.Forms;

namespace DataGridView
{
    static class Program
    {
        /// <summary>
        /// 应用程序的主入口点。
        /// </summary>
        [STAThread]
        static void Main()
        {
            // .NET 6+ WinForms 的推荐写法：
            // 统一应用 DPI 设置、默认字体、视觉样式（等效于原来的
            // EnableVisualStyles + SetCompatibleTextRenderingDefault 组合）
            ApplicationConfiguration.Initialize();
            Application.Run(new Form1());
        }
    }
}
