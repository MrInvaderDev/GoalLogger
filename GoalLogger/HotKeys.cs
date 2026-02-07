using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows;
using SF = System.Windows.Forms;

namespace GoalLogger
{
    class HotKeys
    {
        private readonly Window _window;

        public HotKeys(object sender, System.Windows.Input.KeyEventArgs e, Window windowToGet)
        {
            if (e.Key == Key.Enter)
            {
                if (windowToGet is MainWindow mainWindow)
                {

                }
            }
        }
    }
}