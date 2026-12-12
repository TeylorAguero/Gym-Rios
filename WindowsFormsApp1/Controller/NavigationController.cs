using System;
using System.Windows.Forms;
using WindowsFormsApp1.Services;
using WindowsFormsApp1.Views;

namespace WindowsFormsApp1.Controller
{
    internal sealed class NavigationController
    {
        readonly GymService service;

        public NavigationController(GymService service)
        {
            this.service = service;
        }

        public static string PageFor(string destination)
        {
            switch (destination)
            {
                case "Vencimientos": return "Membresías";
                case "Pagos del mes": return "Registro de pagos";
                default: return destination;
            }
        }

        public BufferedView CreateView(string destination, string query, Action<string> navigate, Action newMember)
        {
            string page = PageFor(destination);
            switch (page)
            {
                case "Resumen":
                    return new Dashboard(service, navigate, newMember);
                case "Socios":
                case "Membresías":
                    return new Members(service, page == "Membresías", query, destination == "Vencimientos");
                default:
                    return new Records(service, page, destination == "Pagos del mes");
            }
        }

        public bool NewMember(IWin32Window owner)
        {
            return Members.NewMember(owner, service);
        }
    }
}
