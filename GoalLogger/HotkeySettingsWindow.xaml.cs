using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using SF = System.Windows.Forms;

namespace GoalLogger
{
    public partial class HotkeySettingsWindow : Window
    {
        public HotkeySettings Settings { get; private set; }

        public HotkeySettingsWindow(Window owner)
        {
            InitializeComponent();
            this.Owner = owner;
            // initialize defaults from main app settings if available
            if (owner is MainWindow mw)
            {
                var s = mw.GetAppSettings();
                // populate individual buttons (hotkeys feature removed; show current settings only)
                ToggleHotkeyButton.Content = FormatHotkey(s.ToggleModifier, s.ToggleKey);
                PositionHotkeyButton.Content = FormatHotkey(s.PositionModifier, s.PositionKey);
                ShowSettingsButton.Content = FormatHotkey(s.ShowSettingsModifier, s.ShowSettingsKey);
                OpacityUpButton.Content = FormatHotkey(s.OpacityUpModifier, s.OpacityUpKey);
                OpacityDownButton.Content = FormatHotkey(s.OpacityDownModifier, s.OpacityDownKey);
                CloseHotkeyButton.Content = FormatHotkey(s.CloseModifier, s.CloseKey);
                // hotkey registration has been removed from the application; no runtime changes performed
            }
            else
            {
                ToggleHotkeyButton.Content = "Ctrl + H";
                ToggleHotkeyButton.Tag = new System.Tuple<uint,int>(0x0002, 0x48);

                PositionHotkeyButton.Content = "Ctrl + L";
                PositionHotkeyButton.Tag = new System.Tuple<uint,int>(0x0002, 0x4C);

                ShowSettingsButton.Content = "Esc";
                ShowSettingsButton.Tag = new System.Tuple<uint,int>(0x0000, 0x1B);

                OpacityUpButton.Content = "Ctrl + +";
                OpacityUpButton.Tag = new System.Tuple<uint,int>(0x0002, 0xBB);

                OpacityDownButton.Content = "Ctrl + -";
                OpacityDownButton.Tag = new System.Tuple<uint,int>(0x0002, 0xBD);

                CloseHotkeyButton.Content = "Ctrl + Alt + X";
                CloseHotkeyButton.Tag = new System.Tuple<uint,int>(0x0002 | 0x0001, 0x58);
            }
        }


        private string FormatHotkey(uint mod, int vk)
        {
            var parts = new System.Collections.Generic.List<string>();
            if ((mod & 0x0002) != 0) parts.Add("Ctrl");
            if ((mod & 0x0001) != 0) parts.Add("Alt");
            if ((mod & 0x0004) != 0) parts.Add("Shift");
            try
            {
                var key = KeyInterop.KeyFromVirtualKey(vk);
                parts.Add(key.ToString());
            }
            catch
            {
                parts.Add(vk.ToString());
            }
            return string.Join(" + ", parts);
        }
        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            // Hotkeys have been removed from the application. Closing without applying changes.
            this.DialogResult = true;
            this.Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }

        private bool _isRecording = false;
        private System.Windows.Controls.Button _activeRecordButton = null;

        private void HotkeyRecordButton_Click(object sender, RoutedEventArgs e)
        {
            // Hotkey recording disabled because global hotkeys were removed.
            System.Windows.MessageBox.Show("Hotkey configuration has been disabled in this build.", "Hotkeys Disabled", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void HotkeySettingsWindow_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (!_isRecording) return;

            // Use system key for Alt combos when necessary
            var actualKey = (e.Key == Key.System) ? e.SystemKey : e.Key;
            int vk = KeyInterop.VirtualKeyFromKey(actualKey);

            // ignore pure modifier keys (generic and left/right) so user can press modifiers then the real key
            const int VK_SHIFT = 0x10;
            const int VK_CONTROL = 0x11;
            const int VK_MENU = 0x12; // Alt
            const int VK_LSHIFT = 0xA0;
            const int VK_RSHIFT = 0xA1;
            const int VK_LCONTROL = 0xA2;
            const int VK_RCONTROL = 0xA3;
            const int VK_LMENU = 0xA4;
            const int VK_RMENU = 0xA5;

            if (vk == VK_SHIFT || vk == VK_CONTROL || vk == VK_MENU || vk == VK_LSHIFT || vk == VK_RSHIFT || vk == VK_LCONTROL || vk == VK_RCONTROL || vk == VK_LMENU || vk == VK_RMENU)
            {
                // keep recording; do not stop on modifier-only presses
                e.Handled = true;
                return;
            }

            if (_activeRecordButton != null)
            {
                // Detect left/right modifier states
                bool leftCtrl = Keyboard.IsKeyDown(Key.LeftCtrl);
                bool rightCtrl = Keyboard.IsKeyDown(Key.RightCtrl);
                bool leftAlt = Keyboard.IsKeyDown(Key.LeftAlt);
                bool rightAlt = Keyboard.IsKeyDown(Key.RightAlt);
                bool leftShift = Keyboard.IsKeyDown(Key.LeftShift);
                bool rightShift = Keyboard.IsKeyDown(Key.RightShift);

                // If both sides of any modifier are pressed, reject and keep recording
                if ((leftCtrl && rightCtrl) || (leftAlt && rightAlt) || (leftShift && rightShift))
                {
                    // show hint to user and continue recording
                    _activeRecordButton.Content = "Use only left or right modifier";
                    e.Handled = true;
                    return;
                }

                uint mod = 0;
                if (leftCtrl || rightCtrl) mod |= 0x0002;
                if (leftAlt || rightAlt) mod |= 0x0001;
                if (leftShift || rightShift) mod |= 0x0004;

                // record only when a non-modifier key is pressed
                _activeRecordButton.Tag = Tuple.Create(mod, vk);
                var parts = new System.Collections.Generic.List<string>();
                if ((mod & 0x0002) != 0) parts.Add("Ctrl");
                if ((mod & 0x0001) != 0) parts.Add("Alt");
                if ((mod & 0x0004) != 0) parts.Add("Shift");
                parts.Add(actualKey.ToString());
                _activeRecordButton.Content = string.Join(" + ", parts);
            }

            e.Handled = true;
            StopRecording();
        }

        private void StopRecording()
        {
            _isRecording = false;
            this.PreviewKeyDown -= HotkeySettingsWindow_PreviewKeyDown;
        }
    }
}
