using System;
using System.Collections.Generic;

namespace FamiStudio
{
    public class MultiPropertyDialog : Dialog
    {
        class PropertyPageTab
        {
            public Button button;
            public Container container;
            public PropertyPage properties;
            public int scrollHeight;
            public bool visible = true;
        }

        private int selectedIndex = 0;
        private List<PropertyPageTab> tabs = new List<PropertyPageTab>();
        private int margin = DpiScaling.ScaleForWindow(8);
        private int tabsSizeX;
        private int tabsSizeY = DpiScaling.ScaleForWindow(32);

        private Button buttonYes;
        private Button buttonNo;

        public delegate void PageCustomActionActivatedDelegate(int page);
        public event PageCustomActionActivatedDelegate PageCustomActionActivated;

        public MultiPropertyDialog(FamiStudioWindow win, string title, int width, bool acceptOnTabsPage = false, int tabsWidth = 150) : base(win, title)
        {
            tabsSizeX = DpiScaling.ScaleForWindow(tabsWidth);
            Move(0, 0, DpiScaling.ScaleForWindow(width), DpiScaling.ScaleForWindow(width));
            Init();
        }

        private void Init()
        {
            buttonYes = new Button("Yes", null);
            buttonYes.Click += ButtonYes_Click;
            buttonYes.ToolTip = "Accept";
            buttonYes.Resize(DpiScaling.ScaleForWindow(36), DpiScaling.ScaleForWindow(36));

            buttonNo = new Button("No", null);
            buttonNo.Click += ButtonNo_Click;
            buttonNo.ToolTip = "Cancel";
            buttonNo.Resize(DpiScaling.ScaleForWindow(36), DpiScaling.ScaleForWindow(36));

            AddControl(buttonYes);
            AddControl(buttonNo);
        }

        // FamiStudio: Dream Update. For windows that only show something.
        public void HideCancelButton()
        {
            buttonNo.Visible = false;
        }

        public PropertyPage AddPropertyPage(string text, string image, int scroll = -1)
        {
            var tab = new PropertyPageTab();
            var scrollBarSize = 0;

            if (scroll > 0)
            {
                var scrollContainer = new ScrollContainer();
                tab.container = scrollContainer;
                scrollBarSize = scrollContainer.ScrollBarSpacing;
            }
            else
            {
                tab.container = new Container();
                tab.container.SetupClipRegion(false);
            }

            tab.button = AddButton(text, image);
            tab.properties = new PropertyPage(tab.container, width - tabsSizeX - margin * 3 - scrollBarSize);
            tab.properties.LayoutChanged += Properties_LayoutChanged;
            tab.scrollHeight = scroll;
            tab.container.Move(tabsSizeX + margin * 2, margin + titleBarSizeY, width - tabsSizeX - margin * 3, 100); // Final height not known yet.
            tabs.Add(tab);

            AddControl(tab.container);

            return tab.properties;
        }

        // FamiStudio: Dream Update. A page can show more properties while the dialog is open : it gets taller if they don't fit.
        private void Properties_LayoutChanged(PropertyPage props)
        {
            var maxHeight = GetMaxPageHeight();

            if (maxHeight > tabs[0].container.Height)
            {
                ResizePages(maxHeight);
                Move(left, Math.Max(0, Math.Min(top, window.Height - height)));
            }
        }

        private int GetMaxPageHeight()
        {
            var maxHeight = 0;
            for (int i = 0; i < tabs.Count; i++)
            {
                if (tabs[i].visible)
                    maxHeight = Math.Max(maxHeight, tabs[i].scrollHeight > 0 ? tabs[i].scrollHeight : tabs[i].properties.LayoutHeight);
            }

            return Math.Max(maxHeight, Width / 2);
        }

        protected override void OnShowDialog()
        {
            var y = margin + titleBarSizeY;
            for (int i = 0; i < tabs.Count; i++)
            {
                var tab = tabs[i];
                tab.button.Visible = tab.visible;
                if (tab.visible)
                {
                    tab.button.Move(margin, y);
                    y += tab.button.Height;
                }
            }

            ResizePages(GetMaxPageHeight());
            SetSelectedTab(0);
            CenterToWindow();
        }

        private void ResizePages(int maxHeight)
        {
            Resize(width, maxHeight + buttonNo.Height + margin * 3 + titleBarSizeY);

            for (int i = 0; i < tabs.Count; i++)
            {
                var tab = tabs[i];
                tab.container.Resize(tab.container.Width, maxHeight, false);

                if (tab.scrollHeight > 0)
                {
                    (tab.container as ScrollContainer).VirtualSizeY = tab.properties.LayoutHeight;
                }
            }

            var buttonY = maxHeight + margin * 2 + titleBarSizeY;
            buttonYes.Move(buttonNo.Visible ? Width - buttonYes.Width * 2 - margin * 2 : Width - buttonYes.Width - margin, buttonY);
            buttonNo.Move(Width - buttonNo.Width - margin, buttonY);
        }
        
        public PropertyPage GetPropertyPage(int idx)
        {
            return tabs[idx].properties;
        }

        public void SetPageVisible(int idx, bool visible)
        {
            tabs[idx].visible = visible;
        }

        public void SetPageBackPage(int idx, int backIdx)
        {
        }

        public void SetPageCustomAction(int idx, string verb)
        {
        }

        public void SwitchToPage(int idx)
        {
        }

        public int SelectedIndex => selectedIndex;

        private Button AddButton(string text, string image)
        {
            var btn = new Button(image, text);
            btn.Resize(tabsSizeX, tabsSizeY);
            btn.Click += Btn_Click;
            AddControl(btn);
            return btn;
        }

        private void Btn_Click(Control sender)
        {
            for (int i = 0; i < tabs.Count; i++)
            {
                if (tabs[i].button == sender)
                {
                    SetSelectedTab(i);
                    break;
                }
            }
        }

        private void SetSelectedTab(int idx)
        {
            selectedIndex = idx;

            for (int i = 0; i < tabs.Count; i++)
            {
                var visible = i == idx;
                tabs[i].button.Font = visible ? fonts.FontMediumBold : fonts.FontMedium;
                tabs[i].container.Visible = visible;

                if (visible)
                    tabs[i].properties.ConditionalSetTextBoxFocus();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            if (!e.Handled)
            {
                if (e.Key == Keys.Enter || e.Key == Keys.KeypadEnter)
                {
                    Close(DialogResult.OK);
                }
                else if (e.Key == Keys.Escape)
                {
                    Close(DialogResult.Cancel);
                }
            }
        }

        private void ButtonYes_Click(Control sender)
        {
            Close(DialogResult.OK);
        }

        private void ButtonNo_Click(Control sender)
        {
            Close(DialogResult.Cancel);
        }
    }
}
