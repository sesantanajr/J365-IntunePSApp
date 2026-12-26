using System;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using J365.IntunePSApp.Core;

namespace J365.IntunePSApp.Views
{
    /// <summary>
    /// Shows the picture whose path is in a box. One on a server is read aside: a server that does not answer takes about
    /// 20 seconds to fail, for every letter typed, and the window stopped with it.
    /// </summary>
    internal sealed class PictureBox
    {
        private readonly Action<BitmapImage> _show;
        private int _request;

        public PictureBox(Action<BitmapImage> show) => _show = show;

        public async void Load(string path)
        {
            int request = ++_request;
            path = (path ?? "").Trim().Trim('"');
            var picture = Ui.IsRemote(path) ? await Task.Run(() => MainWindow.LoadBitmap(path)) : MainWindow.LoadBitmap(path);
            // Another path was typed meanwhile.
            if (request == _request) _show(picture);
        }
    }
}
