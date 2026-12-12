using System.Windows.Forms;

namespace WindowsFormsApp1.Views
{
    internal interface ISearchableView
    {
        void FiltrarPorTexto(string query);
    }

    internal class BufferedView : UserControl
    {
        public BufferedView() { DoubleBuffered = true; }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= 0x02000000;
                return parameters;
            }
        }
    }
}
