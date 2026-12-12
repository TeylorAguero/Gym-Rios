using System;
using System.Windows.Forms;
using WindowsFormsApp1.Controller;
using WindowsFormsApp1.Repository;
using WindowsFormsApp1.Services;
using WindowsFormsApp1.Views;

namespace WindowsFormsApp1
{
    internal static class Program
    {
        internal static NavigationController CreateController()
        {
            return new NavigationController(new GymService(new DemoRepository()));
        }

        /// <summary>
        /// Punto de entrada principal para la aplicación.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Form1());
        }
    }
}
