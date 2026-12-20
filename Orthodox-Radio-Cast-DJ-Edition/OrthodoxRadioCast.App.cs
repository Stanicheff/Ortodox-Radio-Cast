using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace OrthodoxRadioCast
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try { Application.Run(new StudioForm()); }
            catch (Exception ex) { MessageBox.Show("Orthodox Radio Cast could not start.\r\n\r\n" + ex.Message, "Orthodox Radio Cast", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }

    internal sealed class AppSettings
    {
        public string Station { get; set; }
        public List<string> Tracks { get; set; }
        public List<string> Advertisements { get; set; }
        public int AdIntervalMinutes { get; set; }
        public bool AiAdTiming { get; set; }
        public int OutputDevice { get; set; }
        public int MonitorVolume { get; set; }
        public int StreamVolume { get; set; }
        public int MicrophoneVolume { get; set; }
        public int MicDevice { get; set; }
        public int Bass { get; set; }
        public int Mid { get; set; }
        public int Treble { get; set; }
        public bool Enhancer { get; set; }
        public bool SpatialBass { get; set; }

        public AppSettings()
        {
            Station = "My Radio";
            Tracks = new List<string>();
            Advertisements = new List<string>();
            AdIntervalMinutes = 15;
            AiAdTiming = true;
            OutputDevice = -1;
            MonitorVolume = 85;
            StreamVolume = 85;
            MicrophoneVolume = 75;
            MicDevice = 0;
        }
    }

    internal sealed class StudioForm : Form
    {
        private static readonly Color Ink = Color.FromArgb(7, 13, 23);
        private static readonly Color Panel = Color.FromArgb(13, 23, 38);
        private static readonly Color PanelLight = Color.FromArgb(18, 31, 49);
        private static readonly Color Border = Color.FromArgb(37, 57, 79);
        private static readonly Color TextMain = Color.FromArgb(234, 243, 251);
        private static readonly Color TextMuted = Color.FromArgb(139, 162, 184);
        private static readonly Color Cyan = Color.FromArgb(72, 224, 225);
        private static readonly Color Magenta = Color.FromArgb(255, 83, 142);
        private static readonly Color Blue = Color.FromArgb(91, 147, 255);

        private readonly OrthodoxRadioCastAudioEngine engine;
        private readonly AppSettings settings;
        private readonly string dataDirectory;
        private readonly string settingsPath;
        private readonly List<string> tracks = new List<string>();
        private readonly List<string> advertisements = new List<string>();
        private readonly DeckView[] decks = new DeckView[2];
        private readonly Timer refreshTimer;
        private readonly Timer pulseTimer;
        private TableLayoutPanel root;
        private ListView library;
        private ListView adLibrary;
        private NumericUpDown adInterval;
        private CheckBox aiAdTiming;
        private Label libraryCount;
        private TextBox stationName;
        private TextBox m3uAddress;
        private Label statusLabel;
        private Label liveCaption;
        private Label listenerLabel;
        private Label nowPlayingLabel;
        private StatusLight liveLight;
        private AccentButton serverButton;
        private AccentButton stopStationButton;
        private AccentButton autoStartButton;
        private AccentButton autoStopButton;
        private AccentButton micButton;
        private ComboBox micDevices;
        private ComboBox outputDevices;
        private BarSlider monitorSlider;
        private BarSlider streamSlider;
        private BarSlider crossfaderSlider;
        private BarSlider micSlider;
        private Label monitorValue;
        private Label streamValue;
        private Label micValue;
        private Label micStatus;
        private Label liveModeLabel;
        private bool pulse;

        public StudioForm()
        {
            Text = "Orthodox Radio Cast";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1120, 760);
            Size = new Size(1440, 920);
            BackColor = Ink;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Dpi;
            AllowDrop = true;

            dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OrthodoxRadioCast");
            settingsPath = Path.Combine(dataDirectory, "station.json");
            Directory.CreateDirectory(dataDirectory);
            settings = LoadSettings(settingsPath);
            tracks.AddRange(settings.Tracks.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase));
            if (settings.Advertisements != null)
                advertisements.AddRange(settings.Advertisements.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase));

            string toolsDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools");
            string nativeDirectory = Path.Combine(toolsDirectory, Environment.Is64BitProcess ? "x64" : "x86");
            string naudioPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "NAudio.dll");
            string lamePath = Path.Combine(nativeDirectory, "libmp3lame.dll");
            if (!File.Exists(naudioPath) || !File.Exists(lamePath))
                throw new FileNotFoundException("The bundled audio components are missing. Extract the complete Orthodox Radio Cast folder and launch OrthodoxRadioCast.exe from it.");
            OrthodoxRadioCastAudioEngine.SetNativeDirectory(nativeDirectory);
            engine = new OrthodoxRadioCastAudioEngine();
            engine.SetMonitorVolume(settings.MonitorVolume);
            engine.SetStreamVolume(settings.StreamVolume);
            engine.SetMicrophoneVolume(settings.MicrophoneVolume);
            engine.SetAudioEffects(settings.Bass, settings.Mid, settings.Treble, settings.Enhancer, settings.SpatialBass);

            BuildInterface();
            PopulateLibrary();
            PopulateAdvertisements();
            PopulateOutputDevices();
            outputDevices.SelectedIndexChanged += delegate
            {
                if (outputDevices.SelectedIndex < 0) return;
                int deviceNumber = outputDevices.SelectedIndex - 1;
                try
                {
                    engine.SetOutputDevice(deviceNumber);
                    settings.OutputDevice = deviceNumber;
                    SaveSettings();
                    SetStatus("Local audio output: " + outputDevices.SelectedItem, Cyan);
                }
                catch (Exception ex) { ShowError("Could not switch audio output.\r\n\r\n" + ex.Message); }
            };
            PopulateMicrophones();
            ApplySettingsToControls();

            refreshTimer = new Timer();
            refreshTimer.Interval = 120;
            refreshTimer.Tick += delegate
            {
                try
                {
                    engine.Tick();
                    UpdateDecks();
                    UpdateLiveState();
                }
                catch (Exception ex) { SetStatus("Audio update issue: " + ex.Message, Magenta); }
            };
            refreshTimer.Start();
            pulseTimer = new Timer();
            pulseTimer.Interval = 460;
            pulseTimer.Tick += delegate { pulse = !pulse; ApplyPulse(); };
            pulseTimer.Start();

            FormClosing += delegate
            {
                refreshTimer.Stop();
                pulseTimer.Stop();
                SaveSettings();
                try { engine.StopAll(); } catch { }
                try { engine.StopBroadcast(); } catch { }
                try { engine.Dispose(); } catch { }
            };
            DragEnter += OnFilesDragEnter;
            DragDrop += OnFilesDrop;
            Shown += delegate { SetStatus("Ready · load music, choose an output, and start your broadcast", TextMuted); };
        }

        private void BuildInterface()
        {
            root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = Ink;
            root.Padding = new Padding(14, 12, 14, 10);
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            Controls.Add(root);

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildWorkspace(), 0, 1);
            root.Controls.Add(BuildFooter(), 0, 2);
        }

        private Control BuildHeader()
        {
            CardPanel header = new CardPanel();
            header.Dock = DockStyle.Fill;
            header.BackColor = Panel;
            header.Padding = new Padding(18, 8, 14, 8);
            TableLayoutPanel grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Fill;
            grid.BackColor = Panel;
            grid.ColumnCount = 3;
            grid.RowCount = 1;
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            header.Controls.Add(grid);

            FlowLayoutPanel brand = new FlowLayoutPanel();
            brand.Dock = DockStyle.Fill;
            brand.BackColor = Panel;
            brand.WrapContents = false;
            brand.FlowDirection = FlowDirection.LeftToRight;
            brand.Margin = Padding.Empty;
            LogoMark logo = new LogoMark();
            logo.Size = new Size(44, 44);
            logo.Margin = new Padding(0, 7, 12, 0);
            brand.Controls.Add(logo);
            Panel words = new Panel();
            words.Width = 380;
            words.Height = 54;
            words.BackColor = Panel;
            words.Margin = new Padding(0, 3, 0, 0);
            Label title = MakeLabel("ORTHODOX RADIO CAST", 20, TextMain, true);
            title.Location = new Point(0, 1);
            title.AutoSize = true;
            Label subtitle = MakeLabel("LIVE AUDIO STUDIO   /   TWO DECKS   /   ONE STATION", 8.5f, Cyan, true);
            subtitle.Location = new Point(2, 34);
            subtitle.AutoSize = true;
            words.Controls.Add(title);
            words.Controls.Add(subtitle);
            brand.Controls.Add(words);
            grid.Controls.Add(brand, 0, 0);

            FlowLayoutPanel status = new FlowLayoutPanel();
            status.Dock = DockStyle.Fill;
            status.BackColor = Panel;
            status.WrapContents = false;
            status.Margin = Padding.Empty;
            status.Padding = new Padding(0, 9, 0, 0);
            liveLight = new StatusLight();
            liveLight.Size = new Size(14, 14);
            liveLight.Margin = new Padding(0, 7, 8, 0);
            status.Controls.Add(liveLight);
            liveCaption = MakeLabel("STATION OFF", 9.5f, TextMuted, true);
            liveCaption.Name = "liveCaption";
            liveCaption.AutoSize = true;
            liveCaption.Margin = new Padding(0, 5, 16, 0);
            status.Controls.Add(liveCaption);
            nowPlayingLabel = MakeLabel("Nothing playing", 9, TextMuted, false);
            nowPlayingLabel.AutoEllipsis = true;
            nowPlayingLabel.Width = 300;
            nowPlayingLabel.Margin = new Padding(0, 6, 0, 0);
            status.Controls.Add(nowPlayingLabel);
            grid.Controls.Add(status, 1, 0);

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Fill;
            actions.BackColor = Panel;
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.WrapContents = false;
            actions.Padding = new Padding(0, 8, 0, 0);
            actions.Margin = Padding.Empty;
            stopStationButton = MakeButton("STOP STATION", ButtonKind.Danger);
            stopStationButton.Width = 124;
            stopStationButton.Height = 38;
            stopStationButton.Click += delegate { StopStation(); };
            serverButton = MakeButton("START SERVER", ButtonKind.Primary);
            serverButton.Width = 124;
            serverButton.Height = 38;
            serverButton.Click += delegate { StartServer(); };
            actions.Controls.Add(stopStationButton);
            actions.Controls.Add(serverButton);
            grid.Controls.Add(actions, 2, 0);
            return header;
        }

        private Control BuildWorkspace()
        {
            SplitContainer split = new SplitContainer();
            split.Dock = DockStyle.Fill;
            split.Size = new Size(1320, 720);
            split.BackColor = Ink;
            split.BorderStyle = BorderStyle.None;
            split.SplitterWidth = 10;
            split.Panel1MinSize = 250;
            split.Panel2MinSize = 700;
            split.SplitterDistance = 300;
            split.Panel1.Padding = new Padding(0, 10, 4, 0);
            split.Panel2.Padding = new Padding(4, 10, 0, 0);
            split.Panel1.BackColor = Ink;
            split.Panel2.BackColor = Ink;
            split.Panel1.Controls.Add(BuildLibraryCard());
            split.Panel2.Controls.Add(BuildStudio());
            return split;
        }

        private Control BuildLibraryCard()
        {
            CardPanel card = NewCard();
            card.Dock = DockStyle.Fill;
            card.Padding = new Padding(14);
            TableLayoutPanel layout = ColumnLayout(9);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 39));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 32));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            card.Controls.Add(layout);

            FlowLayoutPanel heading = new FlowLayoutPanel();
            heading.Dock = DockStyle.Fill;
            heading.BackColor = Panel;
            heading.WrapContents = false;
            Label label = MakeLabel("YOUR MUSIC", 11, TextMain, true);
            label.AutoSize = true;
            label.Margin = new Padding(0, 9, 12, 0);
            heading.Controls.Add(label);
            libraryCount = MakeLabel("0 tracks", 8, TextMuted, false);
            libraryCount.AutoSize = true;
            libraryCount.Margin = new Padding(0, 12, 0, 0);
            heading.Controls.Add(libraryCount);
            layout.Controls.Add(heading, 0, 0);

            FlowLayoutPanel libraryActions = new FlowLayoutPanel();
            libraryActions.Dock = DockStyle.Fill;
            libraryActions.BackColor = Panel;
            libraryActions.WrapContents = false;
            libraryActions.Margin = Padding.Empty;
            AccentButton add = MakeButton("ADD MUSIC", ButtonKind.Primary);
            add.Width = 120;
            add.Click += delegate { AddMusic(); };
            AccentButton remove = MakeButton("REMOVE", ButtonKind.Neutral);
            remove.Width = 82;
            remove.Click += delegate { RemoveSelected(); };
            libraryActions.Controls.Add(add);
            libraryActions.Controls.Add(remove);
            layout.Controls.Add(libraryActions, 0, 1);

            library = new ListView();
            library.Dock = DockStyle.Fill;
            library.View = View.Details;
            library.FullRowSelect = true;
            library.HideSelection = false;
            library.MultiSelect = true;
            library.BorderStyle = BorderStyle.None;
            library.BackColor = Color.FromArgb(9, 17, 29);
            library.ForeColor = TextMain;
            library.Font = new Font("Segoe UI", 9.5f);
            library.Columns.Add("TRACK", 175);
            library.Columns.Add("FORMAT", 72);
            library.DoubleClick += delegate
            {
                if (SelectedTrack() != null) LoadTrackIntoDeck(0, SelectedTrack());
            };
            layout.Controls.Add(library, 0, 2);

            AccentButton clear = MakeButton("CLEAR LIBRARY", ButtonKind.Neutral);
            clear.Dock = DockStyle.Fill;
            clear.Click += delegate
            {
                tracks.Clear();
                PopulateLibrary();
                SaveSettings();
                SetStatus("Music list cleared", TextMuted);
            };
            layout.Controls.Add(clear, 0, 3);

            Panel hintPanel = new Panel();
            hintPanel.Dock = DockStyle.Fill;
            hintPanel.BackColor = Panel;
            Label hint = MakeLabel("Add songs here, then load one into Deck A or B. AutoDJ analyzes tracks and blends between decks.", 8, TextMuted, false);
            hint.Dock = DockStyle.Fill;
            hint.TextAlign = ContentAlignment.MiddleLeft;
            hintPanel.Controls.Add(hint);
            layout.Controls.Add(hintPanel, 0, 4);

            Label adHeading = MakeLabel("ADVERTISEMENTS", 9, TextMain, true);
            adHeading.Dock = DockStyle.Fill;
            adHeading.TextAlign = ContentAlignment.MiddleLeft;
            layout.Controls.Add(adHeading, 0, 5);

            FlowLayoutPanel adActions = new FlowLayoutPanel();
            adActions.Dock = DockStyle.Fill;
            adActions.BackColor = Panel;
            adActions.WrapContents = false;
            adActions.Margin = Padding.Empty;
            AccentButton addAds = MakeButton("ADD ADS", ButtonKind.Primary);
            addAds.Width = 94;
            addAds.Click += delegate { AddAdvertisements(); };
            AccentButton removeAd = MakeButton("REMOVE", ButtonKind.Neutral);
            removeAd.Width = 72;
            removeAd.Click += delegate { RemoveSelectedAdvertisement(); };
            AccentButton clearAds = MakeButton("CLEAR", ButtonKind.Neutral);
            clearAds.Width = 62;
            clearAds.Click += delegate
            {
                advertisements.Clear();
                PopulateAdvertisements();
                SaveSettings();
            };
            adActions.Controls.Add(addAds);
            adActions.Controls.Add(removeAd);
            adActions.Controls.Add(clearAds);
            layout.Controls.Add(adActions, 0, 6);

            adLibrary = new ListView();
            adLibrary.Dock = DockStyle.Fill;
            adLibrary.View = View.Details;
            adLibrary.FullRowSelect = true;
            adLibrary.HideSelection = false;
            adLibrary.MultiSelect = true;
            adLibrary.BorderStyle = BorderStyle.None;
            adLibrary.BackColor = Color.FromArgb(9, 17, 29);
            adLibrary.ForeColor = TextMain;
            adLibrary.Font = new Font("Segoe UI", 8.5f);
            adLibrary.Columns.Add("AD FILES", 230);
            layout.Controls.Add(adLibrary, 0, 7);

            TableLayoutPanel adTiming = new TableLayoutPanel();
            adTiming.Dock = DockStyle.Fill;
            adTiming.BackColor = Panel;
            adTiming.ColumnCount = 4;
            adTiming.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 94));
            adTiming.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64));
            adTiming.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 50));
            adTiming.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Label intervalLabel = MakeLabel("AD BREAK EVERY", 7.5f, TextMuted, true);
            intervalLabel.Dock = DockStyle.Fill;
            intervalLabel.TextAlign = ContentAlignment.MiddleLeft;
            adInterval = new NumericUpDown();
            adInterval.Minimum = 1;
            adInterval.Maximum = 180;
            adInterval.Value = Clamp(settings.AdIntervalMinutes, 1, 180);
            adInterval.BackColor = Color.FromArgb(8, 16, 28);
            adInterval.ForeColor = TextMain;
            adInterval.BorderStyle = BorderStyle.FixedSingle;
            adInterval.Dock = DockStyle.Fill;
            adInterval.ValueChanged += delegate { SaveSettings(); };
            Label minutesLabel = MakeLabel("MINUTES", 7.5f, TextMuted, false);
            minutesLabel.Dock = DockStyle.Fill;
            minutesLabel.TextAlign = ContentAlignment.MiddleLeft;
            aiAdTiming = new CheckBox();
            aiAdTiming.Text = "AI";
            aiAdTiming.Checked = settings.AiAdTiming;
            aiAdTiming.Dock = DockStyle.Fill;
            aiAdTiming.ForeColor = TextMain;
            aiAdTiming.BackColor = Panel;
            aiAdTiming.Font = new Font("Segoe UI", 8);
            new ToolTip().SetToolTip(aiAdTiming, "Vary ad timing around this interval and play at a natural track boundary.");
            aiAdTiming.CheckedChanged += delegate { SaveSettings(); };
            adTiming.Controls.Add(intervalLabel, 0, 0);
            adTiming.Controls.Add(adInterval, 1, 0);
            adTiming.Controls.Add(minutesLabel, 2, 0);
            adTiming.Controls.Add(aiAdTiming, 3, 0);
            layout.Controls.Add(adTiming, 0, 8);
            card.AllowDrop = true;
            card.DragEnter += OnFilesDragEnter;
            card.DragDrop += OnFilesDrop;
            return card;
        }

        private Control BuildStudio()
        {
            TableLayoutPanel studio = new TableLayoutPanel();
            studio.Dock = DockStyle.Fill;
            studio.BackColor = Ink;
            studio.ColumnCount = 1;
            studio.RowCount = 2;
            studio.RowStyles.Add(new RowStyle(SizeType.Percent, 56));
            studio.RowStyles.Add(new RowStyle(SizeType.Percent, 44));
            studio.Margin = Padding.Empty;
            studio.Padding = Padding.Empty;

            TableLayoutPanel deckRow = new TableLayoutPanel();
            deckRow.Dock = DockStyle.Fill;
            deckRow.BackColor = Ink;
            deckRow.ColumnCount = 2;
            deckRow.RowCount = 1;
            deckRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            deckRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            deckRow.Padding = new Padding(0, 0, 0, 8);
            decks[0] = BuildDeck(0);
            decks[1] = BuildDeck(1);
            deckRow.Controls.Add(decks[0].Card, 0, 0);
            deckRow.Controls.Add(decks[1].Card, 1, 0);
            studio.Controls.Add(deckRow, 0, 0);

            TableLayoutPanel lower = new TableLayoutPanel();
            lower.Dock = DockStyle.Fill;
            lower.BackColor = Ink;
            lower.ColumnCount = 2;
            lower.RowCount = 1;
            lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
            lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
            lower.Padding = new Padding(0, 4, 0, 0);
            lower.Controls.Add(BuildBroadcastCard(), 0, 0);
            lower.Controls.Add(BuildAudioCard(), 1, 0);
            studio.Controls.Add(lower, 0, 1);
            return studio;
        }

        private DeckView BuildDeck(int index)
        {
            DeckView view = new DeckView(index);
            CardPanel card = NewCard();
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(index == 0 ? 0 : 7, 0, index == 0 ? 7 : 0, 0);
            card.Padding = new Padding(14, 11, 14, 12);
            view.Card = card;
            TableLayoutPanel layout = ColumnLayout(9);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.BackColor = Panel;
            card.Controls.Add(layout);

            TableLayoutPanel head = new TableLayoutPanel();
            head.Dock = DockStyle.Fill;
            head.BackColor = Panel;
            head.ColumnCount = 2;
            head.RowCount = 1;
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            view.NameLabel = MakeLabel(index == 0 ? "DECK A" : "DECK B", 10, Cyan, true);
            view.NameLabel.Dock = DockStyle.Fill;
            view.NameLabel.TextAlign = ContentAlignment.MiddleLeft;
            view.StateLabel = MakeLabel("EMPTY", 8, TextMuted, true);
            view.StateLabel.Dock = DockStyle.Fill;
            view.StateLabel.TextAlign = ContentAlignment.MiddleRight;
            head.Controls.Add(view.NameLabel, 0, 0);
            head.Controls.Add(view.StateLabel, 1, 0);
            layout.Controls.Add(head, 0, 0);

            view.TrackLabel = MakeLabel("No song loaded", 10, TextMain, true);
            view.TrackLabel.Dock = DockStyle.Fill;
            view.TrackLabel.AutoEllipsis = true;
            view.TrackLabel.TextAlign = ContentAlignment.MiddleLeft;
            layout.Controls.Add(view.TrackLabel, 0, 1);

            TableLayoutPanel outputs = new TableLayoutPanel();
            outputs.Dock = DockStyle.Fill;
            outputs.BackColor = Panel;
            outputs.ColumnCount = 2;
            outputs.RowCount = 1;
            outputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            outputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            view.LocalButton = MakeButton("APP / HEADPHONES", ButtonKind.Teal);
            view.LocalButton.Margin = new Padding(0, 1, 4, 1);
            view.LocalButton.Click += delegate { ToggleLocal(view.Index); };
            view.OnAirButton = MakeButton("ON AIR", ButtonKind.Live);
            view.OnAirButton.Margin = new Padding(4, 1, 0, 1);
            view.OnAirButton.Click += delegate { ToggleOnAir(view.Index); };
            outputs.Controls.Add(view.LocalButton, 0, 0);
            outputs.Controls.Add(view.OnAirButton, 1, 0);
            layout.Controls.Add(outputs, 0, 2);

            view.Seek = new BarSlider();
            view.Seek.Minimum = 0;
            view.Seek.Maximum = 1000;
            view.Seek.Value = 0;
            view.Seek.AccentColor = Cyan;
            view.Seek.Height = 31;
            view.Seek.Dock = DockStyle.Fill;
            view.Seek.ValueCommitted += delegate(object sender, EventArgs e) { SeekToSlider(view.Index); };
            layout.Controls.Add(view.Seek, 0, 3);

            TableLayoutPanel timeRow = new TableLayoutPanel();
            timeRow.Dock = DockStyle.Fill;
            timeRow.BackColor = Panel;
            timeRow.ColumnCount = 2;
            timeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            timeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            view.PositionLabel = MakeLabel("0:00", 8, TextMuted, false);
            view.DurationLabel = MakeLabel("0:00", 8, TextMuted, false);
            view.PositionLabel.Dock = DockStyle.Fill;
            view.DurationLabel.Dock = DockStyle.Fill;
            view.DurationLabel.TextAlign = ContentAlignment.MiddleRight;
            timeRow.Controls.Add(view.PositionLabel, 0, 0);
            timeRow.Controls.Add(view.DurationLabel, 1, 0);
            layout.Controls.Add(timeRow, 0, 4);

            FlowLayoutPanel seekActions = new FlowLayoutPanel();
            seekActions.Dock = DockStyle.Fill;
            seekActions.BackColor = Panel;
            seekActions.WrapContents = false;
            seekActions.Margin = Padding.Empty;
            Label goLabel = MakeLabel("GO TO", 8, TextMuted, true);
            goLabel.AutoSize = true;
            goLabel.Margin = new Padding(0, 10, 7, 0);
            seekActions.Controls.Add(goLabel);
            view.GoTime = MakeTextBox("0:00");
            view.GoTime.Width = 72;
            view.GoTime.Height = 29;
            view.GoTime.Margin = new Padding(0, 4, 6, 0);
            seekActions.Controls.Add(view.GoTime);
            AccentButton go = MakeButton("JUMP", ButtonKind.Neutral);
            go.Width = 62;
            go.Height = 31;
            go.Margin = new Padding(0, 2, 14, 0);
            go.Click += delegate { SeekToTime(view.Index); };
            view.GoTime.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SeekToTime(view.Index); }
            };
            seekActions.Controls.Add(go);
            AccentButton cue = MakeButton("SET CUE", ButtonKind.Neutral);
            cue.Width = 78;
            cue.Height = 31;
            cue.Margin = new Padding(0, 2, 6, 0);
            cue.Click += delegate { SetCue(view.Index); };
            seekActions.Controls.Add(cue);
            AccentButton recall = MakeButton("RETURN", ButtonKind.Neutral);
            recall.Width = 73;
            recall.Height = 31;
            recall.Margin = new Padding(0, 2, 0, 0);
            recall.Click += delegate { ReturnToCue(view.Index); };
            seekActions.Controls.Add(recall);
            layout.Controls.Add(seekActions, 0, 5);

            TableLayoutPanel transport = new TableLayoutPanel();
            transport.Dock = DockStyle.Fill;
            transport.BackColor = Panel;
            transport.ColumnCount = 3;
            transport.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            transport.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29));
            transport.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29));
            view.LoadButton = MakeButton("LOAD SELECTED", ButtonKind.Primary);
            view.LoadButton.Margin = new Padding(0, 1, 4, 1);
            view.LoadButton.Click += delegate
            {
                string path = SelectedTrack();
                if (path == null) { ShowInfo("Choose a song in Your Music first."); return; }
                LoadTrackIntoDeck(view.Index, path);
            };
            view.PauseButton = MakeButton("PAUSE", ButtonKind.Neutral);
            view.PauseButton.Margin = new Padding(4, 1, 4, 1);
            view.PauseButton.Click += delegate { PauseDeck(view.Index); };
            view.StopButton = MakeButton("STOP", ButtonKind.Neutral);
            view.StopButton.Margin = new Padding(4, 1, 0, 1);
            view.StopButton.Click += delegate { StopDeck(view.Index); };
            transport.Controls.Add(view.LoadButton, 0, 0);
            transport.Controls.Add(view.PauseButton, 1, 0);
            transport.Controls.Add(view.StopButton, 2, 0);
            layout.Controls.Add(transport, 0, 6);

            FlowLayoutPanel hotCues = new FlowLayoutPanel();
            hotCues.Dock = DockStyle.Fill;
            hotCues.BackColor = Panel;
            hotCues.WrapContents = false;
            hotCues.Margin = Padding.Empty;
            Label cueTitle = MakeLabel("HOT CUES", 8, TextMuted, true);
            cueTitle.AutoSize = true;
            cueTitle.Margin = new Padding(0, 10, 8, 0);
            hotCues.Controls.Add(cueTitle);
            for (int cueIndex = 0; cueIndex < 4; cueIndex++)
            {
                int slot = cueIndex;
                AccentButton hotCue = MakeButton("SET " + (slot + 1), ButtonKind.Neutral);
                hotCue.Width = 58;
                hotCue.Height = 31;
                hotCue.Margin = new Padding(2, 2, 2, 0);
                view.HotCueButtons.Add(hotCue);
                hotCue.Click += delegate
                {
                    try
                    {
                        bool set = engine.SetHotCue(view.Index, slot);
                        hotCue.Text = set ? "CUE " + (slot + 1) : "GO " + (slot + 1);
                        UpdateDeck(view.Index);
                        SetStatus(set ? "Hot cue " + (slot + 1) + " saved" : "Jumped to hot cue " + (slot + 1), Cyan);
                    }
                    catch (Exception ex) { ShowError(ex.Message); }
                };
                hotCues.Controls.Add(hotCue);
            }
            layout.Controls.Add(hotCues, 0, 7);

            TableLayoutPanel gain = new TableLayoutPanel();
            gain.Dock = DockStyle.Fill;
            gain.BackColor = Panel;
            gain.ColumnCount = 3;
            gain.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
            gain.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            gain.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 38));
            Label gainTitle = MakeLabel("DECK LEVEL", 8, TextMuted, true);
            gainTitle.Dock = DockStyle.Fill;
            gainTitle.TextAlign = ContentAlignment.MiddleLeft;
            view.Gain = new BarSlider();
            view.Gain.Minimum = 0;
            view.Gain.Maximum = 100;
            view.Gain.Value = 100;
            view.Gain.AccentColor = Blue;
            view.Gain.Dock = DockStyle.Fill;
            view.Gain.Margin = new Padding(0, 3, 4, 3);
            view.Gain.ValueChanged += delegate { engine.SetDeckGain(view.Index, view.Gain.Value); view.GainValue.Text = view.Gain.Value + "%"; };
            view.GainValue = MakeLabel("100%", 8, TextMuted, false);
            view.GainValue.Dock = DockStyle.Fill;
            view.GainValue.TextAlign = ContentAlignment.MiddleRight;
            gain.Controls.Add(gainTitle, 0, 0);
            gain.Controls.Add(view.Gain, 1, 0);
            gain.Controls.Add(view.GainValue, 2, 0);
            layout.Controls.Add(gain, 0, 8);

            return view;
        }

        private Control BuildBroadcastCard()
        {
            CardPanel card = NewCard();
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(0, 0, 7, 0);
            card.Padding = new Padding(14, 10, 14, 12);
            TableLayoutPanel layout = ColumnLayout(7);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 18));
            layout.BackColor = Panel;
            card.Controls.Add(layout);

            Label title = MakeLabel("BROADCAST", 10, TextMain, true);
            title.Dock = DockStyle.Fill;
            title.TextAlign = ContentAlignment.MiddleLeft;
            layout.Controls.Add(title, 0, 0);

            TableLayoutPanel station = new TableLayoutPanel();
            station.Dock = DockStyle.Fill;
            station.BackColor = Panel;
            station.ColumnCount = 2;
            station.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
            station.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Label stationLabel = MakeLabel("STATION NAME", 8, TextMuted, true);
            stationLabel.Dock = DockStyle.Fill;
            stationLabel.TextAlign = ContentAlignment.MiddleLeft;
            stationName = MakeTextBox(settings.Station);
            stationName.Dock = DockStyle.Fill;
            stationName.TextChanged += delegate { engine.SetStationName(stationName.Text); };
            station.Controls.Add(stationLabel, 0, 0);
            station.Controls.Add(stationName, 1, 0);
            layout.Controls.Add(station, 0, 1);

            TableLayoutPanel auto = new TableLayoutPanel();
            auto.Dock = DockStyle.Fill;
            auto.BackColor = Panel;
            auto.ColumnCount = 2;
            auto.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            auto.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            autoStartButton = MakeButton("START AI DJ", ButtonKind.Primary);
            autoStartButton.Margin = new Padding(0, 1, 4, 1);
            autoStartButton.Click += delegate { StartAutoDj(); };
            autoStopButton = MakeButton("STOP AI DJ", ButtonKind.Neutral);
            autoStopButton.Margin = new Padding(4, 1, 0, 1);
            autoStopButton.Click += delegate { StopAutoDj(); };
            auto.Controls.Add(autoStartButton, 0, 0);
            auto.Controls.Add(autoStopButton, 1, 0);
            layout.Controls.Add(auto, 0, 2);

            liveModeLabel = MakeLabel("Manual decks ready", 8, TextMuted, false);
            liveModeLabel.Dock = DockStyle.Fill;
            liveModeLabel.TextAlign = ContentAlignment.MiddleLeft;
            layout.Controls.Add(liveModeLabel, 0, 3);

            TableLayoutPanel links = new TableLayoutPanel();
            links.Dock = DockStyle.Fill;
            links.BackColor = Panel;
            links.ColumnCount = 2;
            links.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 58));
            links.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Label m3uLabel = MakeLabel("M3U URL", 8, TextMuted, true);
            m3uLabel.Dock = DockStyle.Fill;
            m3uLabel.TextAlign = ContentAlignment.MiddleLeft;
            m3uAddress = MakeTextBox("http://localhost:8000/radio.m3u");
            m3uAddress.Dock = DockStyle.Fill;
            m3uAddress.ReadOnly = true;
            links.Controls.Add(m3uLabel, 0, 0);
            links.Controls.Add(m3uAddress, 1, 0);
            layout.Controls.Add(links, 0, 4);

            FlowLayoutPanel linkActions = new FlowLayoutPanel();
            linkActions.Dock = DockStyle.Fill;
            linkActions.BackColor = Panel;
            linkActions.WrapContents = false;
            linkActions.Margin = Padding.Empty;
            AccentButton copy = MakeButton("COPY M3U URL", ButtonKind.Neutral);
            copy.Width = 124;
            copy.Click += delegate
            {
                try { Clipboard.SetText("http://localhost:8000/radio.m3u"); SetStatus("M3U address copied", Cyan); }
                catch (Exception ex) { SetStatus("Could not copy the M3U address: " + ex.Message, Magenta); }
            };
            AccentButton open = MakeButton("OPEN LISTENER PAGE", ButtonKind.Neutral);
            open.Width = 160;
            open.Margin = new Padding(8, 2, 0, 2);
            open.Click += delegate { OpenListenerPage(); };
            listenerLabel = MakeLabel("0 listeners", 8, TextMuted, false);
            listenerLabel.AutoSize = true;
            listenerLabel.Margin = new Padding(12, 10, 0, 0);
            linkActions.Controls.Add(copy);
            linkActions.Controls.Add(open);
            linkActions.Controls.Add(listenerLabel);
            layout.Controls.Add(linkActions, 0, 5);

            Label note = MakeLabel("The built-in listener page includes live playback and a downloadable playlist.", 7.5f, TextMuted, false);
            note.Dock = DockStyle.Fill;
            note.TextAlign = ContentAlignment.MiddleLeft;
            layout.Controls.Add(note, 0, 6);
            return card;
        }

        private Control BuildAudioCard()
        {
            CardPanel card = NewCard();
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(7, 0, 0, 0);
            card.Padding = new Padding(14, 10, 14, 12);
            TableLayoutPanel layout = ColumnLayout(9);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.BackColor = Panel;
            card.Controls.Add(layout);

            Label title = MakeLabel("AUDIO & MONITOR", 10, TextMain, true);
            title.Dock = DockStyle.Fill;
            title.TextAlign = ContentAlignment.MiddleLeft;
            layout.Controls.Add(title, 0, 0);
            monitorSlider = MakeMixerRow(layout, 1, "LOCAL MIX", settings.MonitorVolume, Cyan, out monitorValue);
            monitorSlider.ValueChanged += delegate { engine.SetMonitorVolume(monitorSlider.Value); monitorValue.Text = monitorSlider.Value + "%"; };
            streamSlider = MakeMixerRow(layout, 2, "ON-AIR STREAM", settings.StreamVolume, Magenta, out streamValue);
            streamSlider.ValueChanged += delegate { engine.SetStreamVolume(streamSlider.Value); streamValue.Text = streamSlider.Value + "%"; };
            Label crossValue;
            crossfaderSlider = MakeMixerRow(layout, 3, "CROSSFADER A / B", 50, Blue, out crossValue);
            crossValue.Text = "CENTER";
            crossfaderSlider.ValueChanged += delegate
            {
                engine.SetCrossfader(crossfaderSlider.Value);
                crossValue.Text = crossfaderSlider.Value == 50 ? "CENTER" :
                    (crossfaderSlider.Value < 50 ? "A " + (50 - crossfaderSlider.Value) * 2 + "%" : "B " + (crossfaderSlider.Value - 50) * 2 + "%");
            };

            TableLayoutPanel outputSelect = new TableLayoutPanel();
            outputSelect.Dock = DockStyle.Fill;
            outputSelect.BackColor = Panel;
            outputSelect.ColumnCount = 2;
            outputSelect.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76));
            outputSelect.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Label outputLabel = MakeLabel("APP OUTPUT", 8, TextMuted, true);
            outputLabel.Dock = DockStyle.Fill;
            outputLabel.TextAlign = ContentAlignment.MiddleLeft;
            outputDevices = new ComboBox();
            outputDevices.Dock = DockStyle.Fill;
            outputDevices.DropDownStyle = ComboBoxStyle.DropDownList;
            StyleCombo(outputDevices);
            outputSelect.Controls.Add(outputLabel, 0, 0);
            outputSelect.Controls.Add(outputDevices, 1, 0);
            layout.Controls.Add(outputSelect, 0, 4);

            TableLayoutPanel micSelect = new TableLayoutPanel();
            micSelect.Dock = DockStyle.Fill;
            micSelect.BackColor = Panel;
            micSelect.ColumnCount = 2;
            micSelect.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76));
            micSelect.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Label micLabel = MakeLabel("MIC INPUT", 8, TextMuted, true);
            micLabel.Dock = DockStyle.Fill;
            micLabel.TextAlign = ContentAlignment.MiddleLeft;
            micDevices = new ComboBox();
            micDevices.Dock = DockStyle.Fill;
            micDevices.DropDownStyle = ComboBoxStyle.DropDownList;
            StyleCombo(micDevices);
            micSelect.Controls.Add(micLabel, 0, 0);
            micSelect.Controls.Add(micDevices, 1, 0);
            layout.Controls.Add(micSelect, 0, 5);

            micSlider = MakeMixerRow(layout, 6, "MIC LEVEL", settings.MicrophoneVolume, Blue, out micValue);
            micSlider.ValueChanged += delegate { engine.SetMicrophoneVolume(micSlider.Value); micValue.Text = micSlider.Value + "%"; };

            TableLayoutPanel micActions = new TableLayoutPanel();
            micActions.Dock = DockStyle.Fill;
            micActions.BackColor = Panel;
            micActions.ColumnCount = 2;
            micActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            micActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            micButton = MakeButton("MIC OFF AIR", ButtonKind.Neutral);
            micButton.Margin = new Padding(0, 1, 4, 1);
            micButton.Click += delegate { ToggleMicrophone(); };
            AccentButton effects = MakeButton("AUDIO EFFECTS", ButtonKind.Neutral);
            effects.Margin = new Padding(4, 1, 0, 1);
            effects.Click += delegate { ShowEffects(); };
            micActions.Controls.Add(micButton, 0, 0);
            micActions.Controls.Add(effects, 1, 0);
            layout.Controls.Add(micActions, 0, 7);

            micStatus = MakeLabel("APP / HEADPHONES controls local deck audio; ON AIR is independent.", 7.5f, TextMuted, false);
            micStatus.Dock = DockStyle.Fill;
            micStatus.TextAlign = ContentAlignment.MiddleLeft;
            layout.Controls.Add(micStatus, 0, 8);
            return card;
        }

        private BarSlider MakeMixerRow(TableLayoutPanel parent, int row, string caption, int initial, Color accent, out Label valueLabel)
        {
            TableLayoutPanel line = new TableLayoutPanel();
            line.Dock = DockStyle.Fill;
            line.BackColor = Panel;
            line.ColumnCount = 3;
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 38));
            Label name = MakeLabel(caption, 7.7f, TextMuted, true);
            name.Dock = DockStyle.Fill;
            name.TextAlign = ContentAlignment.MiddleLeft;
            BarSlider slider = new BarSlider();
            slider.Minimum = 0;
            slider.Maximum = 100;
            slider.Value = Clamp(initial, 0, 100);
            slider.AccentColor = accent;
            slider.Dock = DockStyle.Fill;
            slider.Margin = new Padding(0, 3, 4, 3);
            valueLabel = MakeLabel(slider.Value + "%", 8, TextMuted, false);
            valueLabel.Dock = DockStyle.Fill;
            valueLabel.TextAlign = ContentAlignment.MiddleRight;
            line.Controls.Add(name, 0, 0);
            line.Controls.Add(slider, 1, 0);
            line.Controls.Add(valueLabel, 2, 0);
            parent.Controls.Add(line, 0, row);
            return slider;
        }

        private Control BuildFooter()
        {
            TableLayoutPanel footer = new TableLayoutPanel();
            footer.Dock = DockStyle.Fill;
            footer.BackColor = Ink;
            footer.ColumnCount = 2;
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 76));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
            statusLabel = MakeLabel("Ready", 8, TextMuted, false);
            statusLabel.Dock = DockStyle.Fill;
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            Label footerTag = MakeLabel("ORTHODOX RADIO CAST   /   BUILT-IN STREAM SERVER", 7, TextMuted, true);
            footerTag.Dock = DockStyle.Fill;
            footerTag.TextAlign = ContentAlignment.MiddleRight;
            footer.Controls.Add(statusLabel, 0, 0);
            footer.Controls.Add(footerTag, 1, 0);
            return footer;
        }

        private void ShowEffects()
        {
            Form dialog = new Form();
            dialog.Text = "Audio effects";
            dialog.StartPosition = FormStartPosition.CenterParent;
            dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
            dialog.MinimizeBox = false;
            dialog.MaximizeBox = false;
            dialog.ClientSize = new Size(480, 360);
            dialog.BackColor = Ink;
            dialog.ForeColor = TextMain;
            dialog.Font = Font;
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.BackColor = Ink;
            layout.Padding = new Padding(18);
            layout.ColumnCount = 1;
            layout.RowCount = 7;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            dialog.Controls.Add(layout);
            Label title = MakeLabel("SHAPE THE SOUND", 13, Cyan, true);
            title.Dock = DockStyle.Fill;
            title.TextAlign = ContentAlignment.MiddleLeft;
            layout.Controls.Add(title, 0, 0);
            BarSlider bass = MakeEffectRow(layout, 1, "BASS", -100, 100, settings.Bass);
            BarSlider mid = MakeEffectRow(layout, 2, "MID", -100, 100, settings.Mid);
            BarSlider treble = MakeEffectRow(layout, 3, "TREBLE", -100, 100, settings.Treble);
            CheckBox enhancer = MakeCheck("Audio enhancer", settings.Enhancer);
            CheckBox spatial = MakeCheck("3D sound + extra bass", settings.SpatialBass);
            layout.Controls.Add(enhancer, 0, 4);
            layout.Controls.Add(spatial, 0, 5);
            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.BackColor = Ink;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            AccentButton close = MakeButton("DONE", ButtonKind.Primary);
            close.Width = 92;
            close.Click += delegate { dialog.Close(); };
            buttons.Controls.Add(close);
            layout.Controls.Add(buttons, 0, 6);
            EventHandler update = delegate
            {
                settings.Bass = bass.Value;
                settings.Mid = mid.Value;
                settings.Treble = treble.Value;
                settings.Enhancer = enhancer.Checked;
                settings.SpatialBass = spatial.Checked;
                engine.SetAudioEffects(settings.Bass, settings.Mid, settings.Treble, settings.Enhancer, settings.SpatialBass);
            };
            bass.ValueChanged += update;
            mid.ValueChanged += update;
            treble.ValueChanged += update;
            enhancer.CheckedChanged += update;
            spatial.CheckedChanged += update;
            dialog.ShowDialog(this);
        }

        private BarSlider MakeEffectRow(TableLayoutPanel parent, int row, string labelText, int minimum, int maximum, int value)
        {
            TableLayoutPanel line = new TableLayoutPanel();
            line.Dock = DockStyle.Fill;
            line.BackColor = Ink;
            line.ColumnCount = 3;
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 74));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
            Label label = MakeLabel(labelText, 8, TextMuted, true);
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            BarSlider slider = new BarSlider();
            slider.Minimum = minimum;
            slider.Maximum = maximum;
            slider.Value = Clamp(value, minimum, maximum);
            slider.AccentColor = Cyan;
            slider.Dock = DockStyle.Fill;
            Label current = MakeLabel(slider.Value.ToString(CultureInfo.InvariantCulture), 8, TextMuted, false);
            current.Dock = DockStyle.Fill;
            current.TextAlign = ContentAlignment.MiddleRight;
            slider.ValueChanged += delegate { current.Text = slider.Value.ToString(CultureInfo.InvariantCulture); };
            line.Controls.Add(label, 0, 0);
            line.Controls.Add(slider, 1, 0);
            line.Controls.Add(current, 2, 0);
            parent.Controls.Add(line, 0, row);
            return slider;
        }

        private CheckBox MakeCheck(string text, bool initial)
        {
            CheckBox check = new CheckBox();
            check.Text = text;
            check.Checked = initial;
            check.Dock = DockStyle.Fill;
            check.ForeColor = TextMain;
            check.BackColor = Ink;
            check.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            check.Padding = new Padding(4, 0, 0, 0);
            return check;
        }

        private void PopulateMicrophones()
        {
            micDevices.Items.Clear();
            try
            {
                int count = OrthodoxRadioCastAudioEngine.GetMicrophoneDeviceCount();
                for (int i = 0; i < count; i++) micDevices.Items.Add(OrthodoxRadioCastAudioEngine.GetMicrophoneDeviceName(i));
            }
            catch { }
            if (micDevices.Items.Count == 0)
            {
                micDevices.Items.Add("No microphone found");
                micDevices.SelectedIndex = 0;
                micDevices.Enabled = false;
                micButton.Enabled = false;
            }
            else
            {
                micDevices.SelectedIndex = Math.Min(Math.Max(0, settings.MicDevice), micDevices.Items.Count - 1);
                micDevices.Enabled = true;
                micButton.Enabled = true;
            }
        }

        private void PopulateOutputDevices()
        {
            outputDevices.BeginUpdate();
            outputDevices.Items.Clear();
            outputDevices.Items.Add("Default Windows output");
            int count = OrthodoxRadioCastAudioEngine.GetOutputDeviceCount();
            for (int i = 0; i < count; i++)
            {
                string name = OrthodoxRadioCastAudioEngine.GetOutputDeviceName(i);
                outputDevices.Items.Add(String.IsNullOrWhiteSpace(name) ? "Playback device " + (i + 1) : name);
            }
            int selected = settings.OutputDevice + 1;
            if (selected < 0 || selected >= outputDevices.Items.Count) selected = 0;
            outputDevices.SelectedIndex = selected;
            outputDevices.EndUpdate();
            engine.SetOutputDevice(selected - 1);
        }

        private void ApplySettingsToControls()
        {
            monitorSlider.Value = Clamp(settings.MonitorVolume, 0, 100);
            streamSlider.Value = Clamp(settings.StreamVolume, 0, 100);
            micSlider.Value = Clamp(settings.MicrophoneVolume, 0, 100);
            monitorValue.Text = monitorSlider.Value + "%";
            streamValue.Text = streamSlider.Value + "%";
            micValue.Text = micSlider.Value + "%";
            for (int i = 0; i < decks.Length; i++)
            {
                decks[i].Gain.Value = 100;
                decks[i].GainValue.Text = "100%";
            }
        }

        private void PopulateLibrary()
        {
            library.BeginUpdate();
            library.Items.Clear();
            foreach (string path in tracks)
            {
                ListViewItem item = new ListViewItem(Path.GetFileNameWithoutExtension(path));
                item.Tag = path;
                item.SubItems.Add(Path.GetExtension(path).TrimStart('.').ToUpperInvariant());
                library.Items.Add(item);
            }
            library.EndUpdate();
            libraryCount.Text = tracks.Count + (tracks.Count == 1 ? " track" : " tracks");
            autoStartButton.Enabled = tracks.Count > 0 && !engine.IsAutoDj;
        }

        private void AddMusic()
        {
            OpenFileDialog dialog = new OpenFileDialog();
            dialog.Title = "Add songs to Orthodox Radio Cast";
            dialog.Filter = "Audio files|*.mp3;*.wav;*.wma;*.aac;*.m4a;*.aif;*.aiff|All files|*.*";
            dialog.Multiselect = true;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            AddFiles(dialog.FileNames);
        }

        private void AddAdvertisements()
        {
            OpenFileDialog dialog = new OpenFileDialog();
            dialog.Title = "Add station advertisement audio";
            dialog.Filter = "Audio files|*.mp3;*.wav;*.wma;*.aac;*.m4a;*.aif;*.aiff|All files|*.*";
            dialog.Multiselect = true;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            foreach (string path in dialog.FileNames)
                if (IsSupportedAudio(path) && !advertisements.Contains(path, StringComparer.OrdinalIgnoreCase))
                    advertisements.Add(path);
            PopulateAdvertisements();
            SaveSettings();
        }

        private void RemoveSelectedAdvertisement()
        {
            foreach (ListViewItem item in adLibrary.SelectedItems)
                advertisements.Remove(item.Tag as string);
            PopulateAdvertisements();
            SaveSettings();
        }

        private void PopulateAdvertisements()
        {
            if (adLibrary == null) return;
            adLibrary.BeginUpdate();
            adLibrary.Items.Clear();
            foreach (string path in advertisements.Where(File.Exists))
            {
                ListViewItem item = new ListViewItem(Path.GetFileName(path));
                item.Tag = path;
                adLibrary.Items.Add(item);
            }
            adLibrary.EndUpdate();
        }

        private void AddFiles(IEnumerable<string> paths)
        {
            int before = tracks.Count;
            foreach (string path in paths)
            {
                if (!File.Exists(path)) continue;
                if (!tracks.Contains(path, StringComparer.OrdinalIgnoreCase)) tracks.Add(path);
            }
            PopulateLibrary();
            PopulateAdvertisements();
            SaveSettings();
            SetStatus("Added " + (tracks.Count - before) + " song(s)", Cyan);
        }

        private void RemoveSelected()
        {
            foreach (ListViewItem item in library.SelectedItems)
            {
                string path = item.Tag as string;
                if (path != null) tracks.RemoveAll(delegate(string candidate) { return String.Equals(candidate, path, StringComparison.OrdinalIgnoreCase); });
            }
            PopulateLibrary();
            SaveSettings();
        }

        private string SelectedTrack()
        {
            return library.SelectedItems.Count == 0 ? null : library.SelectedItems[0].Tag as string;
        }

        private void LoadTrackIntoDeck(int index, string path)
        {
            if (engine.IsAutoDj) StopAutoDj();
            try
            {
                engine.LoadDeck(index, path);
                DeckView view = decks[index];
                view.TrackLabel.Text = Path.GetFileNameWithoutExtension(path);
                for (int cueSlot = 0; cueSlot < view.HotCueButtons.Count; cueSlot++)
                    view.HotCueButtons[cueSlot].Text = "SET " + (cueSlot + 1);
                view.Seek.Value = 0;
                view.PositionLabel.Text = "0:00";
                view.DurationLabel.Text = FormatTime(engine.GetDeckDuration(index));
                SetStatus("Loaded into Deck " + (index == 0 ? "A" : "B"), Cyan);
            }
            catch (Exception ex) { ShowError("This song could not be loaded.\r\n\r\n" + ex.Message); }
        }

        private void ToggleLocal(int index)
        {
            try
            {
                if (engine.DeckPlaying(index)) engine.StopPreview(index);
                else engine.PreviewDeck(index);
                SetStatus("Deck " + (index == 0 ? "A" : "B") + (engine.DeckPlaying(index) ? " local audio on" : " local audio off"), Cyan);
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void ToggleOnAir(int index)
        {
            try
            {
                if (engine.IsAutoDj) StopAutoDj();
                if (engine.DeckOnAir(index)) engine.PauseDeck(index);
                else
                {
                    EnsureBroadcasting();
                    engine.PlayDeck(index);
                }
                SetStatus("Deck " + (index == 0 ? "A" : "B") + " on-air output updated", Magenta);
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void PauseDeck(int index)
        {
            try { engine.PauseDeck(index); SetStatus("Deck paused", TextMuted); }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void StopDeck(int index)
        {
            try { engine.StopDeck(index); SetStatus("Deck stopped", TextMuted); }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void SeekToSlider(int index)
        {
            double duration = engine.GetDeckDuration(index);
            if (duration <= 0) return;
            try
            {
                engine.SeekDeck(index, duration * (decks[index].Seek.Value / 1000.0));
                UpdateDeck(index);
            }
            catch (Exception ex) { ShowError("Could not seek to that position.\r\n\r\n" + ex.Message); }
        }

        private void SeekToTime(int index)
        {
            DeckView view = decks[index];
            double seconds;
            if (!TryParseTime(view.GoTime.Text, out seconds))
            {
                ShowInfo("Enter a time like 0:34 or 1:02:15.");
                view.GoTime.Focus();
                view.GoTime.SelectAll();
                return;
            }
            double duration = engine.GetDeckDuration(index);
            if (duration <= 0) { ShowInfo("Load a song into this deck first."); return; }
            if (seconds > duration) { ShowInfo("That time is past the end of this song."); return; }
            try
            {
                engine.SeekDeck(index, seconds);
                UpdateDeck(index);
                SetStatus("Jumped to " + FormatTime(engine.GetDeckPosition(index)), Cyan);
            }
            catch (Exception ex) { ShowError("Could not seek to that position.\r\n\r\n" + ex.Message); }
        }

        private void SetCue(int index)
        {
            try { engine.SetCue(index); SetStatus("Cue saved at " + FormatTime(engine.GetDeckPosition(index)), Cyan); }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void ReturnToCue(int index)
        {
            try { engine.ReturnToCue(index); UpdateDeck(index); SetStatus("Returned to cue point", Cyan); }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void StartServer()
        {
            try
            {
                EnsureBroadcasting();
                SetStatus("Listener server is ready at http://localhost:8000/", Cyan);
                OpenListenerPage();
            }
            catch (Exception ex) { ShowError("The station server could not start. Port 8000 may already be in use.\r\n\r\n" + ex.Message); }
        }

        private void EnsureBroadcasting()
        {
            string name = String.IsNullOrWhiteSpace(stationName.Text) ? "My Radio" : stationName.Text.Trim();
            stationName.Text = name;
            engine.SetStationName(name);
            if (!engine.IsBroadcasting) engine.StartBroadcast(name, 8000);
            SaveSettings();
        }

        private void StartAutoDj()
        {
            if (tracks.Count == 0) { ShowInfo("Add at least one song to Your Music first."); return; }
            try
            {
                EnsureBroadcasting();
                engine.StartAutoDj(tracks.ToArray(), advertisements.ToArray(), (int)adInterval.Value, aiAdTiming.Checked);
                autoStartButton.Enabled = false;
                autoStopButton.Enabled = true;
                liveModeLabel.Text = "AI DJ · 8–16 SEC BLENDS · ADS " + (advertisements.Count == 0 ? "OFF" : (aiAdTiming.Checked ? "AI TIMED · " : "EVERY ") + adInterval.Value + " MIN");
                liveModeLabel.ForeColor = Cyan;
                SetStatus("AI DJ is live · tempo and loudness matched two-deck blends" + (advertisements.Count == 0 ? "" : " · ads scheduled"), Cyan);
            }
            catch (Exception ex) { ShowError("AutoDJ could not start. Check that the library songs still exist.\r\n\r\n" + ex.Message); }
        }

        private void StopAutoDj()
        {
            try
            {
                engine.StopAutoDj();
                engine.StopDeck(0);
                engine.StopDeck(1);
                autoStartButton.Enabled = tracks.Count > 0;
                autoStopButton.Enabled = false;
                liveModeLabel.Text = "Manual decks ready";
                liveModeLabel.ForeColor = TextMuted;
                SetStatus("AI DJ stopped", TextMuted);
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void StopStation()
        {
            try
            {
                engine.StopAll();
                engine.StopBroadcast();
                autoStartButton.Enabled = tracks.Count > 0;
                autoStopButton.Enabled = false;
                liveModeLabel.Text = "Manual decks ready";
                liveModeLabel.ForeColor = TextMuted;
                SetStatus("Station stopped", TextMuted);
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void ToggleMicrophone()
        {
            try
            {
                if (engine.IsMicrophoneRunning)
                {
                    engine.StopMicrophone();
                    SetStatus("Microphone stopped", TextMuted);
                }
                else
                {
                    if (micDevices.SelectedIndex < 0 || !micDevices.Enabled) { ShowInfo("Choose an available microphone first."); return; }
                    EnsureBroadcasting();
                    settings.MicDevice = micDevices.SelectedIndex;
                    engine.StartMicrophone(micDevices.SelectedIndex);
                    SetStatus("Microphone is live · headphones recommended", Magenta);
                }
            }
            catch (Exception ex) { ShowError("The microphone could not start. Check the selected input device.\r\n\r\n" + ex.Message); }
        }

        private void OpenListenerPage()
        {
            try { System.Diagnostics.Process.Start("http://localhost:8000/"); }
            catch (Exception ex) { ShowError("The listener page could not be opened.\r\n\r\n" + ex.Message); }
        }

        private void UpdateDecks()
        {
            for (int i = 0; i < decks.Length; i++) UpdateDeck(i);
        }

        private void UpdateDeck(int index)
        {
            DeckView view = decks[index];
            string path = engine.GetDeckPath(index);
            if (!String.IsNullOrEmpty(path))
                view.TrackLabel.Text = File.Exists(path) ? Path.GetFileNameWithoutExtension(path) : "Song file is missing";
            else view.TrackLabel.Text = "No song loaded";
            double duration = engine.GetDeckDuration(index);
            double position = engine.GetDeckPosition(index);
            if (!view.Seek.IsDragging && duration > 0)
                view.Seek.Value = Clamp((int)Math.Round(position / duration * 1000.0), 0, 1000);
            else if (duration <= 0 && !view.Seek.IsDragging) view.Seek.Value = 0;
            view.PositionLabel.Text = FormatTime(position);
            view.DurationLabel.Text = FormatTime(duration);
            bool onAir = engine.DeckOnAir(index);
            bool playing = engine.DeckPlaying(index);
            view.StateLabel.Text = !String.IsNullOrEmpty(path) ? (onAir ? (playing ? "ON AIR + LOCAL" : "ON AIR · LOCAL MUTED") : (playing ? "LOCAL MONITOR" : "LOADED")) : "EMPTY";
            view.StateLabel.ForeColor = onAir ? Magenta : (playing ? Cyan : TextMuted);
            view.LocalButton.Active = playing;
            view.OnAirButton.Active = onAir;
            view.LocalButton.PulsePhase = pulse;
            view.OnAirButton.PulsePhase = pulse;
            view.PauseButton.Enabled = playing || onAir;
            view.StopButton.Enabled = !String.IsNullOrEmpty(path);
            view.GoTime.Enabled = duration > 0;
            view.LoadButton.Enabled = !engine.IsAutoDj;
            view.LocalButton.Enabled = duration > 0;
            view.OnAirButton.Enabled = !engine.IsAutoDj;
            view.Seek.Enabled = duration > 0 && !engine.IsAutoDj;
        }

        private void UpdateLiveState()
        {
            bool broadcasting = engine.IsBroadcasting;
            bool mic = engine.IsMicrophoneRunning;
            bool hasLiveAudio = engine.DeckOnAir(0) || engine.DeckOnAir(1) || mic;
            liveLight.Live = broadcasting;
            Label caption = liveCaption;
            if (caption != null)
            {
                caption.Text = broadcasting ? (hasLiveAudio ? "ON AIR" : "SERVER READY") : "STATION OFF";
                caption.ForeColor = broadcasting ? (hasLiveAudio ? Magenta : Cyan) : TextMuted;
            }
            serverButton.Enabled = !broadcasting;
            serverButton.Text = broadcasting ? "SERVER READY" : "START SERVER";
            stopStationButton.Enabled = broadcasting || engine.IsAutoDj || mic || engine.DeckPlaying(0) || engine.DeckPlaying(1);
            autoStopButton.Enabled = engine.IsAutoDj;
            autoStartButton.Enabled = tracks.Count > 0 && !engine.IsAutoDj;
            micButton.Active = mic;
            micButton.Text = mic ? "MIC LIVE" : "MIC OFF AIR";
            micButton.PulsePhase = pulse;
            micStatus.Text = mic ? "Mic, app preview, and on-air audio play in the local mix." : "App preview and on-air audio play together locally.";
            micStatus.ForeColor = mic ? Magenta : TextMuted;
            listenerLabel.Text = engine.ListenerCount + (engine.ListenerCount == 1 ? " listener" : " listeners");
            nowPlayingLabel.Text = engine.NowPlaying;
            if (engine.IsAutoDj)
            {
                liveModeLabel.Text = "AUTODJ · RANDOM PLAY · 5 SECOND BLENDS";
                liveModeLabel.ForeColor = Cyan;
            }
            else if (!engine.IsBroadcasting)
            {
                liveModeLabel.Text = "Manual decks ready";
                liveModeLabel.ForeColor = TextMuted;
            }
            if (!String.IsNullOrEmpty(engine.LastError)) SetStatus("Stream audio issue: " + engine.LastError, Magenta);
        }

        private void ApplyPulse()
        {
            foreach (DeckView view in decks)
            {
                view.LocalButton.PulsePhase = pulse;
                view.OnAirButton.PulsePhase = pulse;
                view.LocalButton.Invalidate();
                view.OnAirButton.Invalidate();
            }
            micButton.PulsePhase = pulse;
            micButton.Invalidate();
        }

        private void OnFilesDragEnter(object sender, DragEventArgs e)
        {
            e.Effect = e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void OnFilesDrop(object sender, DragEventArgs e)
        {
            string[] paths = e.Data == null ? null : e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null) return;
            AddFiles(paths.Where(delegate(string path) { return IsSupportedAudio(path); }));
        }

        private static bool IsSupportedAudio(string path)
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            return extension == ".mp3" || extension == ".wav" || extension == ".wma" || extension == ".aac" || extension == ".m4a" || extension == ".aif" || extension == ".aiff";
        }

        private static bool TryParseTime(string text, out double seconds)
        {
            seconds = -1;
            string value = (text ?? String.Empty).Trim();
            if (Regex.IsMatch(value, @"^\d+(\.\d+)?$"))
                return Double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out seconds) && seconds >= 0;
            TimeSpan parsed;
            string[] formats = new string[] { @"m\:ss", @"mm\:ss", @"h\:mm\:ss", @"hh\:mm\:ss" };
            if (TimeSpan.TryParseExact(value, formats, CultureInfo.InvariantCulture, TimeSpanStyles.None, out parsed) && parsed.TotalSeconds >= 0)
            {
                seconds = parsed.TotalSeconds;
                return true;
            }
            return false;
        }

        private static string FormatTime(double seconds)
        {
            if (Double.IsNaN(seconds) || Double.IsInfinity(seconds) || seconds < 0) seconds = 0;
            TimeSpan time = TimeSpan.FromSeconds(seconds);
            if (time.TotalHours >= 1) return time.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture);
            return time.ToString(@"m\:ss", CultureInfo.InvariantCulture);
        }

        private void SetStatus(string text, Color color)
        {
            if (statusLabel == null) return;
            statusLabel.Text = text;
            statusLabel.ForeColor = color;
        }

        private void SaveSettings()
        {
            try
            {
                settings.Station = stationName == null || String.IsNullOrWhiteSpace(stationName.Text) ? "My Radio" : stationName.Text.Trim();
                settings.Tracks = tracks.ToList();
                settings.Advertisements = advertisements.ToList();
                if (adInterval != null) settings.AdIntervalMinutes = (int)adInterval.Value;
                if (aiAdTiming != null) settings.AiAdTiming = aiAdTiming.Checked;
                if (outputDevices != null && outputDevices.SelectedIndex >= 0)
                    settings.OutputDevice = outputDevices.SelectedIndex - 1;
                if (monitorSlider != null) settings.MonitorVolume = monitorSlider.Value;
                if (streamSlider != null) settings.StreamVolume = streamSlider.Value;
                if (micSlider != null) settings.MicrophoneVolume = micSlider.Value;
                if (micDevices != null && micDevices.SelectedIndex >= 0) settings.MicDevice = micDevices.SelectedIndex;
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                File.WriteAllText(settingsPath, serializer.Serialize(settings));
            }
            catch (Exception ex) { SetStatus("Could not save settings: " + ex.Message, Magenta); }
        }

        private static AppSettings LoadSettings(string path)
        {
            if (!File.Exists(path))
            {
                string legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RadioDesk", "station.json");
                path = File.Exists(legacy) ? legacy : path;
            }
            if (File.Exists(path))
            {
                try
                {
                    AppSettings saved = new JavaScriptSerializer().Deserialize<AppSettings>(File.ReadAllText(path));
                    if (saved != null)
                    {
                        if (saved.Tracks == null) saved.Tracks = new List<string>();
                        if (saved.Advertisements == null) saved.Advertisements = new List<string>();
                        if (saved.AdIntervalMinutes < 1 || saved.AdIntervalMinutes > 180) saved.AdIntervalMinutes = 15;
                        if (String.IsNullOrWhiteSpace(saved.Station)) saved.Station = "My Radio";
                        return saved;
                    }
                }
                catch { }
            }
            return new AppSettings();
        }

        private void ShowInfo(string message)
        {
            MessageBox.Show(this, message, "Orthodox Radio Cast", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ShowError(string message)
        {
            MessageBox.Show(this, message, "Orthodox Radio Cast", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }

        private static TableLayoutPanel ColumnLayout(int rows)
        {
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = rows;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.Margin = Padding.Empty;
            layout.BackColor = Panel;
            return layout;
        }

        private static CardPanel NewCard()
        {
            CardPanel card = new CardPanel();
            card.BackColor = Panel;
            card.BorderColor = Border;
            return card;
        }

        private static Label MakeLabel(string text, float size, Color color, bool bold)
        {
            Label label = new Label();
            label.Text = text;
            label.ForeColor = color;
            label.BackColor = Color.Transparent;
            label.Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
            label.AutoEllipsis = true;
            label.Margin = Padding.Empty;
            return label;
        }

        private static TextBox MakeTextBox(string text)
        {
            TextBox box = new TextBox();
            box.Text = text;
            box.BackColor = Color.FromArgb(8, 16, 28);
            box.ForeColor = TextMain;
            box.BorderStyle = BorderStyle.FixedSingle;
            box.Font = new Font("Segoe UI", 9);
            box.Margin = Padding.Empty;
            return box;
        }

        private static AccentButton MakeButton(string text, ButtonKind kind)
        {
            AccentButton button = new AccentButton();
            button.Text = text;
            button.Kind = kind;
            button.Dock = DockStyle.Fill;
            button.MinimumSize = new Size(58, 30);
            button.Margin = new Padding(2);
            return button;
        }

        private static void StyleCombo(ComboBox combo)
        {
            combo.BackColor = Color.FromArgb(8, 16, 28);
            combo.ForeColor = TextMain;
            combo.FlatStyle = FlatStyle.Flat;
            combo.Font = new Font("Segoe UI", 8.5f);
        }

        private sealed class DeckView
        {
            public readonly int Index;
            public CardPanel Card;
            public Label NameLabel;
            public Label StateLabel;
            public Label TrackLabel;
            public Label PositionLabel;
            public Label DurationLabel;
            public Label GainValue;
            public AccentButton LocalButton;
            public AccentButton OnAirButton;
            public AccentButton LoadButton;
            public AccentButton PauseButton;
            public AccentButton StopButton;
            public TextBox GoTime;
            public BarSlider Seek;
            public BarSlider Gain;
            public readonly List<AccentButton> HotCueButtons = new List<AccentButton>();
            public DeckView(int index) { Index = index; }
        }
    }

    internal enum ButtonKind { Neutral, Primary, Teal, Live, Danger }

    internal sealed class AccentButton : Button
    {
        private bool active;
        private bool pulsePhase;
        public ButtonKind Kind { get; set; }
        public bool Active { get { return active; } set { if (active != value) { active = value; Invalidate(); } } }
        public bool PulsePhase { get { return pulsePhase; } set { if (pulsePhase != value) { pulsePhase = value; Invalidate(); } } }

        public AccentButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = StudioFormColor.PanelLight;
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent == null ? StudioFormColor.Panel : Parent.BackColor);
            Rectangle bounds = new Rectangle(1, 1, Math.Max(0, Width - 3), Math.Max(0, Height - 3));
            Color baseColor = StudioFormColor.ButtonBase;
            Color edge = StudioFormColor.Border;
            switch (Kind)
            {
                case ButtonKind.Primary: baseColor = Active ? StudioFormColor.CyanBright : StudioFormColor.CyanDark; edge = StudioFormColor.Cyan; break;
                case ButtonKind.Teal: baseColor = Active ? (PulsePhase ? StudioFormColor.TealBright : StudioFormColor.TealDark) : StudioFormColor.ButtonBase; edge = Active ? StudioFormColor.TealBright : StudioFormColor.Border; break;
                case ButtonKind.Live: baseColor = Active ? (PulsePhase ? StudioFormColor.PinkBright : StudioFormColor.PinkDark) : StudioFormColor.ButtonBase; edge = Active ? StudioFormColor.PinkBright : StudioFormColor.Border; break;
                case ButtonKind.Danger: baseColor = StudioFormColor.ButtonBase; edge = StudioFormColor.PinkDark; break;
                default: break;
            }
            if (!Enabled) { baseColor = Color.FromArgb(24, 34, 47); edge = Color.FromArgb(38, 51, 67); }
            using (GraphicsPath path = Rounded(bounds, 7))
            using (LinearGradientBrush brush = new LinearGradientBrush(bounds, Shift(baseColor, 8), baseColor, LinearGradientMode.Vertical))
            using (Pen pen = new Pen(edge, Active ? 1.5f : 1f))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, bounds, Enabled ? ForeColor : StudioFormColor.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (Focused && ShowFocusCues)
            {
                Rectangle focus = Rectangle.Inflate(bounds, -5, -5);
                ControlPaint.DrawFocusRectangle(e.Graphics, focus, ForeColor, baseColor);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }

        private static Color Shift(Color c, int amount)
        {
            return Color.FromArgb(c.A, Math.Min(255, c.R + amount), Math.Min(255, c.G + amount), Math.Min(255, c.B + amount));
        }

        internal static GraphicsPath Rounded(Rectangle rect, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            if (rect.Width < d || rect.Height < d) { path.AddRectangle(rect); return path; }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal static class StudioFormColor
    {
        public static readonly Color Panel = Color.FromArgb(13, 23, 38);
        public static readonly Color PanelLight = Color.FromArgb(18, 31, 49);
        public static readonly Color ButtonBase = Color.FromArgb(20, 34, 52);
        public static readonly Color Border = Color.FromArgb(43, 64, 87);
        public static readonly Color Muted = Color.FromArgb(115, 139, 162);
        public static readonly Color Cyan = Color.FromArgb(72, 224, 225);
        public static readonly Color CyanBright = Color.FromArgb(30, 144, 157);
        public static readonly Color CyanDark = Color.FromArgb(19, 63, 78);
        public static readonly Color TealBright = Color.FromArgb(20, 172, 159);
        public static readonly Color TealDark = Color.FromArgb(12, 71, 76);
        public static readonly Color PinkBright = Color.FromArgb(214, 55, 111);
        public static readonly Color PinkDark = Color.FromArgb(83, 30, 57);
    }

    internal sealed class CardPanel : Panel
    {
        public Color BorderColor { get; set; }
        public CardPanel()
        {
            BorderColor = StudioFormColor.Border;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = AccentButton.Rounded(bounds, 11))
            using (Pen pen = new Pen(BorderColor, 1f)) e.Graphics.DrawPath(pen, path);
        }
    }

    internal sealed class StatusLight : Control
    {
        private bool live;
        public bool Live { get { return live; } set { if (live != value) { live = value; Invalidate(); } } }
        public StatusLight() { SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Color color = Live ? StudioFormColor.PinkBright : StudioFormColor.Muted;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush glow = new SolidBrush(Color.FromArgb(50, color))) e.Graphics.FillEllipse(glow, 0, 0, Width - 1, Height - 1);
            using (SolidBrush dot = new SolidBrush(color)) e.Graphics.FillEllipse(dot, 3, 3, Math.Max(2, Width - 7), Math.Max(2, Height - 7));
        }
    }

    internal sealed class LogoMark : Control
    {
        public LogoMark() { SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(2, 2, Width - 5, Height - 5);
            using (LinearGradientBrush fill = new LinearGradientBrush(r, StudioFormColor.CyanBright, StudioFormColor.CyanDark, 45f))
            using (GraphicsPath path = AccentButton.Rounded(r, 10)) e.Graphics.FillPath(fill, path);
            using (Pen pen = new Pen(StudioFormColor.Cyan, 2.2f))
            {
                e.Graphics.DrawArc(pen, 11, 12, 22, 22, 205, 130);
                e.Graphics.DrawArc(pen, 15, 16, 14, 14, 205, 130);
            }
            using (SolidBrush dot = new SolidBrush(Color.White)) e.Graphics.FillEllipse(dot, 20, 20, 5, 5);
        }
    }

    internal sealed class BarSlider : Control
    {
        private int minimum;
        private int maximum = 100;
        private int value;
        private bool dragging;
        private Color accentColor = StudioFormColor.Cyan;
        public event EventHandler ValueChanged;
        public event EventHandler ValueCommitted;
        public bool IsDragging { get { return dragging; } }
        public int Minimum { get { return minimum; } set { minimum = value; if (maximum < minimum) maximum = minimum; Value = this.value; } }
        public int Maximum { get { return maximum; } set { maximum = value; if (minimum > maximum) minimum = maximum; Value = this.value; } }
        public int Value
        {
            get { return value; }
            set
            {
                int next = Math.Max(minimum, Math.Min(maximum, value));
                if (this.value == next) return;
                this.value = next;
                Invalidate();
                EventHandler handler = ValueChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }
        public Color AccentColor { get { return accentColor; } set { accentColor = value; Invalidate(); } }

        public BarSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            BackColor = StudioFormColor.Panel;
            Height = 30;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int left = 9;
            int right = Math.Max(left + 1, Width - 10);
            int cy = Height / 2;
            Rectangle baseTrack = new Rectangle(left, cy - 2, right - left, 4);
            using (SolidBrush track = new SolidBrush(Color.FromArgb(40, 56, 75))) e.Graphics.FillRectangle(track, baseTrack);
            double fraction = maximum == minimum ? 0 : (value - minimum) / (double)(maximum - minimum);
            int thumbX = left + (int)Math.Round((right - left) * fraction);
            using (SolidBrush active = new SolidBrush(accentColor)) e.Graphics.FillRectangle(active, left, cy - 2, Math.Max(0, thumbX - left), 4);
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(52, accentColor))) e.Graphics.FillEllipse(halo, thumbX - 10, cy - 10, 20, 20);
            using (SolidBrush thumb = new SolidBrush(Enabled ? Color.FromArgb(244, 250, 255) : StudioFormColor.Muted)) e.Graphics.FillEllipse(thumb, thumbX - 5, cy - 5, 10, 10);
            using (Pen outline = new Pen(accentColor, 1.5f)) e.Graphics.DrawEllipse(outline, thumbX - 5, cy - 5, 10, 10);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            Focus();
            dragging = true;
            Capture = true;
            SetFromPoint(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging) SetFromPoint(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!dragging || e.Button != MouseButtons.Left) return;
            SetFromPoint(e.X);
            dragging = false;
            Capture = false;
            Invalidate();
            EventHandler handler = ValueCommitted;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int step = Math.Max(1, (maximum - minimum) / 100);
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) { Value -= step; e.Handled = true; }
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) { Value += step; e.Handled = true; }
            else return;
            EventHandler handler = ValueCommitted;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private void SetFromPoint(int x)
        {
            int left = 9;
            int right = Math.Max(left + 1, Width - 10);
            double fraction = Math.Max(0, Math.Min(1, (x - left) / (double)(right - left)));
            Value = minimum + (int)Math.Round(fraction * (maximum - minimum));
        }
    }
}
