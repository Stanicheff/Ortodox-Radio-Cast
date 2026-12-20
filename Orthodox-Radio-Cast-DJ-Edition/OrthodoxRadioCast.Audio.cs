using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

public sealed class OrthodoxRadioCastAudioEngine : IDisposable
{
    private const int SampleRate = 44100;
    private readonly object gate = new object();
    private readonly MixingSampleProvider monitorMixer;
    private readonly MixingSampleProvider streamMixer;
    private readonly DualBusSampleProvider audioBuses;
    private readonly VolumeSampleProvider localOutput;
    private WaveInEvent microphone;
    private BufferedWaveProvider streamMicrophoneBuffer;
    private VolumeSampleProvider streamMicrophoneProvider;
    private BufferedWaveProvider monitorMicrophoneBuffer;
    private VolumeSampleProvider monitorMicrophoneProvider;
    private readonly Deck[] decks = new Deck[] { new Deck(), new Deck() };
    private WaveOutEvent output;
    private int outputDeviceNumber = -1;
    private OrthodoxRadioCastStreamServer server;
    private LameMp3Encoder encoder;
    private float monitorVolume = 1.0f;
    private float streamVolume = 1.0f;
    private float microphoneVolume = 1.0f;
    private int crossfader = 50;
    private float bassBoost;
    private float midBoost;
    private float trebleBoost;
    private bool enhancerEnabled;
    private bool spatialBassEnabled;
    private bool autoDj;
    private bool autoTransition;
    private int autoCurrentDeck;
    private int autoNextDeck;
    private DateTime autoTransitionStart;
    private double autoTransitionLength;
    private readonly List<string> autoTracks = new List<string>();
    private readonly List<string> autoBag = new List<string>();
    private readonly List<string> autoAdvertisements = new List<string>();
    private readonly List<string> autoAdBag = new List<string>();
    private readonly Dictionary<string, TrackProfile> trackProfiles = new Dictionary<string, TrackProfile>(StringComparer.OrdinalIgnoreCase);
    private string autoLastTrack = String.Empty;
    private int autoAdIntervalSeconds;
    private bool autoRandomAdTiming;
    private DateTime autoNextAdAt;
    private bool autoCurrentIsAd;
    private bool autoNextIsAd;
    private readonly Random random = new Random();

    public OrthodoxRadioCastAudioEngine()
    {
        monitorMixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, 2));
        monitorMixer.ReadFully = true;
        streamMixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, 2));
        streamMixer.ReadFully = true;
        audioBuses = new DualBusSampleProvider(monitorMixer, streamMixer, gate);
        localOutput = new VolumeSampleProvider(audioBuses);
    }

    public static void SetNativeDirectory(string directory)
    {
        NativeMethods.SetDllDirectory(directory);
    }

    public static int GetMicrophoneDeviceCount() { return WaveIn.DeviceCount; }
    public static string GetMicrophoneDeviceName(int deviceNumber) { return WaveIn.GetCapabilities(deviceNumber).ProductName; }
    public static int GetOutputDeviceCount() { return WaveOut.DeviceCount; }
    public static string GetOutputDeviceName(int deviceNumber) { return WaveOut.GetCapabilities(deviceNumber).ProductName; }

    public bool IsBroadcasting { get { lock (gate) return server != null && server.IsRunning; } }
    public bool IsAutoDj { get { lock (gate) return autoDj; } }
    public int ListenerCount { get { lock (gate) return server == null ? 0 : server.ListenerCount; } }
    public string LastError { get { return audioBuses.LastError; } }
    public string NowPlaying { get { lock (gate) return server == null ? CurrentDeckTitle() : server.NowPlaying; } }
    public bool IsMicrophoneRunning { get { lock (gate) return microphone != null; } }

    public void StartBroadcast(string stationName, int port)
    {
        lock (gate)
        {
            if (server != null && server.IsRunning)
            {
                server.SetStation(stationName);
                return;
            }
            OrthodoxRadioCastStreamServer newServer = new OrthodoxRadioCastStreamServer();
            newServer.Start(port, stationName);
            try
            {
                encoder = new LameMp3Encoder(newServer);
                encoder.SetVolume(streamVolume);
                audioBuses.SetEncoder(encoder);
                server = newServer;
            }
            catch
            {
                newServer.Stop();
                throw;
            }
        }
    }

    public void StopBroadcast()
    {
        lock (gate)
        {
            audioBuses.SetEncoder(null);
            if (encoder != null)
            {
                try { encoder.Dispose(); } catch { }
                encoder = null;
            }
            if (server != null)
            {
                server.Stop();
                server = null;
            }
        }
    }

    public void SetStationName(string name)
    {
        lock (gate) if (server != null) server.SetStation(name);
    }

    public void SetNowPlaying(string title)
    {
        lock (gate) if (server != null) server.SetNowPlaying(title);
    }

    public void SetMonitorVolume(int percent)
    {
        lock (gate)
        {
            monitorVolume = Math.Max(0, Math.Min(100, percent)) / 100.0f;
            localOutput.Volume = monitorVolume;
        }
    }

    public void SetOutputDevice(int deviceNumber)
    {
        lock (gate)
        {
            if (deviceNumber < -1 || deviceNumber >= WaveOut.DeviceCount)
                throw new InvalidOperationException("Select an available Windows playback device.");
            bool resume = output != null && output.PlaybackState == PlaybackState.Playing;
            if (output != null)
            {
                try { output.Stop(); } catch { }
                try { output.Dispose(); } catch { }
                output = null;
            }
            outputDeviceNumber = deviceNumber;
            if (resume)
            {
                EnsureOutput();
                output.Play();
            }
        }
    }

    public void SetStreamVolume(int percent)
    {
        lock (gate)
        {
            streamVolume = Math.Max(0, Math.Min(100, percent)) / 100.0f;
            if (encoder != null) encoder.SetVolume(streamVolume);
        }
    }

    public void SetCrossfader(int percent)
    {
        lock (gate)
        {
            crossfader = Math.Max(0, Math.Min(100, percent));
            ApplyGains();
        }
    }

    public void SetMicrophoneVolume(int percent)
    {
        lock (gate)
        {
            microphoneVolume = Math.Max(0, Math.Min(100, percent)) / 100.0f;
            if (streamMicrophoneProvider != null) streamMicrophoneProvider.Volume = microphoneVolume;
            if (monitorMicrophoneProvider != null) monitorMicrophoneProvider.Volume = microphoneVolume;
        }
    }

    public void SetAudioEffects(int bassPercent, int midPercent, int treblePercent, bool enhancer, bool spatialBass)
    {
        lock (gate)
        {
            bassBoost = Math.Max(-100, Math.Min(100, bassPercent)) / 100.0f;
            midBoost = Math.Max(-100, Math.Min(100, midPercent)) / 100.0f;
            trebleBoost = Math.Max(-100, Math.Min(100, treblePercent)) / 100.0f;
            enhancerEnabled = enhancer;
            spatialBassEnabled = spatialBass;
            audioBuses.SetEffects(bassBoost, midBoost, trebleBoost, enhancerEnabled, spatialBassEnabled);
        }
    }

    public void StartMicrophone(int deviceNumber)
    {
        lock (gate)
        {
            StopMicrophoneInternal();
            if (deviceNumber < 0 || deviceNumber >= WaveIn.DeviceCount)
                throw new InvalidOperationException("Select an available microphone first.");

            WaveInEvent input = new WaveInEvent();
            input.DeviceNumber = deviceNumber;
            input.WaveFormat = new WaveFormat(SampleRate, 16, 1);
            input.BufferMilliseconds = 50;
            input.NumberOfBuffers = 3;
            BufferedWaveProvider streamBuffer = CreateMicrophoneBuffer(input.WaveFormat);
            VolumeSampleProvider streamProvider = new VolumeSampleProvider(
                new StereoAdapterSampleProvider(streamBuffer.ToSampleProvider()));
            BufferedWaveProvider monitorBuffer = CreateMicrophoneBuffer(input.WaveFormat);
            VolumeSampleProvider monitorProvider = new VolumeSampleProvider(
                new StereoAdapterSampleProvider(monitorBuffer.ToSampleProvider()));
            streamProvider.Volume = microphoneVolume;
            monitorProvider.Volume = microphoneVolume;
            input.DataAvailable += delegate(object sender, WaveInEventArgs args)
            {
                if (args.BytesRecorded > 0)
                {
                    streamBuffer.AddSamples(args.Buffer, 0, args.BytesRecorded);
                    monitorBuffer.AddSamples(args.Buffer, 0, args.BytesRecorded);
                }
            };

            microphone = input;
            streamMicrophoneBuffer = streamBuffer;
            streamMicrophoneProvider = streamProvider;
            monitorMicrophoneBuffer = monitorBuffer;
            monitorMicrophoneProvider = monitorProvider;
            try
            {
                streamMixer.AddMixerInput(streamProvider);
                monitorMixer.AddMixerInput(monitorProvider);
                input.StartRecording();
                EnsureOutput();
                if (output.PlaybackState != PlaybackState.Playing) output.Play();
            }
            catch
            {
                StopMicrophoneInternal();
                throw;
            }
        }
    }

    public void StopMicrophone()
    {
        lock (gate) StopMicrophoneInternal();
    }

    private void StopMicrophoneInternal()
    {
        WaveInEvent oldInput = microphone;
        VolumeSampleProvider oldStreamProvider = streamMicrophoneProvider;
        VolumeSampleProvider oldMonitorProvider = monitorMicrophoneProvider;
        microphone = null;
        streamMicrophoneBuffer = null;
        streamMicrophoneProvider = null;
        monitorMicrophoneProvider = null;
        monitorMicrophoneBuffer = null;
        if (oldStreamProvider != null)
        {
            try { streamMixer.RemoveMixerInput(oldStreamProvider); } catch { }
        }
        if (oldMonitorProvider != null)
        {
            try { monitorMixer.RemoveMixerInput(oldMonitorProvider); } catch { }
        }
        if (oldInput != null)
        {
            try { oldInput.StopRecording(); } catch { }
            try { oldInput.Dispose(); } catch { }
        }
    }

    public string GetDeckPath(int index)
    {
        lock (gate) return GetDeck(index).Path;
    }

    public bool DeckLoaded(int index)
    {
        lock (gate) return GetDeck(index).Source != null;
    }

    public bool DeckPlaying(int index)
    {
        lock (gate) return GetDeck(index).Playing;
    }

    public bool DeckOnAir(int index)
    {
        lock (gate) return GetDeck(index).OnAir;
    }

    public double GetDeckPosition(int index)
    {
        lock (gate)
        {
            Deck d = GetDeck(index);
            if (d.Source == null) return 0;
            try { return (d.OnAir ? d.StreamSource : d.Source).CurrentTime.TotalSeconds; } catch { return 0; }
        }
    }

    public double GetDeckDuration(int index)
    {
        lock (gate)
        {
            Deck d = GetDeck(index);
            if (d.Source == null) return 0;
            try { return d.Source.TotalTime.TotalSeconds; } catch { return 0; }
        }
    }

    public void LoadDeck(int index, string path)
    {
        if (String.IsNullOrEmpty(path) || !File.Exists(path)) throw new FileNotFoundException("That song could not be found.", path);
        Deck d = GetDeck(index);
        WaveStream monitorSource = null;
        WaveStream streamSource = null;
        try
        {
            VolumeSampleProvider monitorProvider = CreateDeckProvider(path, out monitorSource);
            VolumeSampleProvider streamProvider = CreateDeckProvider(path, out streamSource);
            lock (gate)
            {
                RemoveProvider(d);
            d.Source = monitorSource;
            d.StreamSource = streamSource;
            d.Provider = monitorProvider;
            d.StreamProvider = streamProvider;
            d.Path = path;
            d.Playing = false;
            d.OnAir = false;
            d.CuePosition = 0;
            d.HotCues = new double[4];
            d.HotCueSet = new bool[4];
            d.Gain = 1.0f;
            ApplyGains();
            }
        }
        catch
        {
            if (monitorSource != null) try { monitorSource.Dispose(); } catch { }
            if (streamSource != null) try { streamSource.Dispose(); } catch { }
            throw;
        }
    }

    public void PlayDeck(int index)
    {
        // Decks are independent: bringing one on air leaves the other on air.
        StartDeck(index, true, false);
    }

    public void PreviewDeck(int index)
    {
        StartDeck(index, false, false);
    }

    public void StopPreview(int index)
    {
        lock (gate)
        {
            Deck d = GetDeck(index);
            if (d.Playing && d.Provider != null)
            {
                try { monitorMixer.RemoveMixerInput(d.Provider); } catch { }
            }
            d.Playing = false;
        }
    }

    private void StartDeck(int index, bool onAir, bool interruptOther)
    {
        lock (gate)
        {
        Deck d = GetDeck(index);
        if (d.Source == null || d.Provider == null || d.StreamSource == null || d.StreamProvider == null)
            throw new InvalidOperationException("Load a song into this deck first.");
        if (onAir)
        {
            if (interruptOther)
            {
                Deck other = GetDeck(1 - index);
                if (other.OnAir && other.StreamProvider != null)
                {
                    try { other.Source.CurrentTime = other.StreamSource.CurrentTime; } catch { }
                    try { streamMixer.RemoveMixerInput(other.StreamProvider); } catch { }
                    other.OnAir = false;
                    other.Playing = false;
                }
            }
            if (!d.OnAir)
            {
                if (!d.Playing && d.Source.CurrentTime >= d.Source.TotalTime)
                {
                    d.Source.Position = 0;
                    d.StreamSource.Position = 0;
                }
                d.StreamSource.CurrentTime = d.Source.CurrentTime;
                streamMixer.AddMixerInput(d.StreamProvider);
                d.OnAir = true;
            }
        }
        else
        {
            if (!d.Playing)
            {
                if (d.OnAir)
                    d.Source.CurrentTime = d.StreamSource.CurrentTime;
                else if (d.Source.CurrentTime >= d.Source.TotalTime)
                {
                    d.Source.Position = 0;
                    d.StreamSource.Position = 0;
                }
                monitorMixer.AddMixerInput(d.Provider);
                d.Playing = true;
            }
        }
        EnsureOutput();
        if (output.PlaybackState != PlaybackState.Playing) output.Play();
        ApplyGains();
        if (!autoDj && server != null) server.SetNowPlaying(CurrentDeckTitle());
        }
    }

    public void PauseDeck(int index)
    {
        lock (gate)
        {
        Deck d = GetDeck(index);
        if (d.OnAir)
        {
            try { d.Source.CurrentTime = d.StreamSource.CurrentTime; } catch { }
            if (d.StreamProvider != null) { try { streamMixer.RemoveMixerInput(d.StreamProvider); } catch { } }
        }
        if (d.Playing && d.Provider != null) { try { monitorMixer.RemoveMixerInput(d.Provider); } catch { } }
        d.Playing = false;
        d.OnAir = false;
        if (!autoDj && server != null) server.SetNowPlaying(CurrentDeckTitle());
        }
    }

    public void StopDeck(int index)
    {
        lock (gate)
        {
        Deck d = GetDeck(index);
        if (d.OnAir && d.StreamProvider != null) { try { streamMixer.RemoveMixerInput(d.StreamProvider); } catch { } }
        if (d.Playing && d.Provider != null) { try { monitorMixer.RemoveMixerInput(d.Provider); } catch { } }
        d.Playing = false;
        d.OnAir = false;
        if (d.Source != null) d.Source.Position = 0;
        if (d.StreamSource != null) d.StreamSource.Position = 0;
        if (!autoDj && server != null) server.SetNowPlaying(CurrentDeckTitle());
        }
    }

    public void SeekDeck(int index, double seconds)
    {
        lock (gate)
        {
            Deck d = GetDeck(index);
            if (d.Source == null || d.StreamSource == null) return;
            double duration = d.Source.TotalTime.TotalSeconds;
            seconds = Math.Max(0, Math.Min(duration, seconds));
            bool wasPlaying = d.Playing;
            bool wasOnAir = d.OnAir;
            TimeSpan target = TimeSpan.FromSeconds(seconds);
            if (wasOnAir) { try { streamMixer.RemoveMixerInput(d.StreamProvider); } catch { } }
            if (wasPlaying) { try { monitorMixer.RemoveMixerInput(d.Provider); } catch { } }
            try
            {
                d.Source.CurrentTime = target;
                d.StreamSource.CurrentTime = target;
            }
            finally
            {
                if (wasOnAir) streamMixer.AddMixerInput(d.StreamProvider);
                if (wasPlaying) monitorMixer.AddMixerInput(d.Provider);
            }
        }
    }

    public void SetCue(int index)
    {
        lock (gate)
        {
            Deck d = GetDeck(index);
            if (d.Source != null) d.CuePosition = GetDeckPosition(index);
        }
    }

    public void ReturnToCue(int index)
    {
        lock (gate)
        {
            Deck d = GetDeck(index);
            if (d.Source == null) return;
            bool wasPlaying = d.Playing;
            if (wasPlaying) PauseDeck(index);
            SeekDeck(index, d.CuePosition);
        }
    }

    public double GetCuePosition(int index)
    {
        lock (gate) return GetDeck(index).CuePosition;
    }

    public void SetDeckGain(int index, int percent)
    {
        lock (gate)
        {
            Deck d = GetDeck(index);
            d.Gain = Math.Max(0, Math.Min(100, percent)) / 100.0f;
            ApplyGains();
        }
    }

    // First press stores a hot cue; later presses jump back to it.
    public bool SetHotCue(int index, int slot)
    {
        lock (gate)
        {
            Deck d = GetDeck(index);
            if (slot < 0 || slot >= 4) throw new ArgumentOutOfRangeException("slot");
            if (d.Source == null) throw new InvalidOperationException("Load a song into this deck first.");
            if (!d.HotCueSet[slot])
            {
                d.HotCues[slot] = GetDeckPosition(index);
                d.HotCueSet[slot] = true;
                return true;
            }
            SeekDeck(index, d.HotCues[slot]);
            return false;
        }
    }

    public void StartAutoDj(string[] paths)
    {
        StartAutoDj(paths, new string[0], 15);
    }

    public void StartAutoDj(string[] paths, string[] adPaths, int adIntervalMinutes)
    {
        StartAutoDj(paths, adPaths, adIntervalMinutes, false);
    }

    public void StartAutoDj(string[] paths, string[] adPaths, int adIntervalMinutes, bool randomAdTiming)
    {
        lock (gate)
        {
            if (paths == null || paths.Length == 0) throw new InvalidOperationException("Add at least one song to the music list first.");
            StopAutoDj();
            StopDeck(0);
            StopDeck(1);
            autoTracks.Clear();
            foreach (string path in paths)
                if (!String.IsNullOrWhiteSpace(path) && File.Exists(path)) autoTracks.Add(path);
            if (autoTracks.Count == 0) throw new InvalidOperationException("None of the songs in the list can be found.");
            autoAdvertisements.Clear();
            if (adPaths != null)
                foreach (string adPath in adPaths)
                    if (!String.IsNullOrWhiteSpace(adPath) && File.Exists(adPath)) autoAdvertisements.Add(adPath);
            autoAdBag.Clear();
            autoAdIntervalSeconds = Math.Max(1, Math.Min(180, adIntervalMinutes)) * 60;
            autoRandomAdTiming = randomAdTiming;
            autoCurrentIsAd = false;
            autoNextIsAd = false;
            foreach (string path in autoTracks) GetTrackProfile(path);
            foreach (string path in autoAdvertisements) GetTrackProfile(path);
            autoNextAdAt = DateTime.UtcNow.AddSeconds(NextAdDelaySeconds());
            autoBag.Clear();
            autoLastTrack = String.Empty;
            autoCurrentDeck = 0;
            string first = SelectSmartTrack(String.Empty);
            LoadDeck(autoCurrentDeck, first);
            autoDj = true;
            autoTransition = false;
            SetAutoGains(1.0, 0.0);
            PlayDeck(autoCurrentDeck);
            if (server != null) server.SetNowPlaying(Path.GetFileNameWithoutExtension(first));
        }
    }

    public void StopAutoDj()
    {
        lock (gate)
        {
            autoDj = false;
            autoTransition = false;
            autoTracks.Clear();
            autoBag.Clear();
            autoAdvertisements.Clear();
            autoAdBag.Clear();
            autoCurrentIsAd = false;
            autoNextIsAd = false;
            if (server != null) server.SetNowPlaying(CurrentDeckTitle());
            ApplyGains();
        }
    }

    public void Tick()
    {
        lock (gate)
        {
        if (!autoDj) return;
        if (autoTransition)
        {
            double elapsed = (DateTime.UtcNow - autoTransitionStart).TotalSeconds;
            double progress = autoTransitionLength <= 0 ? 1 : Math.Max(0, Math.Min(1, elapsed / autoTransitionLength));
            double angle = progress * Math.PI / 2.0;
            SetAutoGains(Math.Cos(angle), Math.Sin(angle));
            if (progress >= 1.0)
            {
                bool wasAd = autoCurrentIsAd;
                StopDeck(autoCurrentDeck);
                autoCurrentDeck = autoNextDeck;
                autoCurrentIsAd = autoNextIsAd;
                autoTransition = false;
                if (wasAd && !autoCurrentIsAd) autoNextAdAt = DateTime.UtcNow.AddSeconds(NextAdDelaySeconds());
                if (server != null) server.SetNowPlaying(CurrentDeckTitle());
            }
            return;
        }

        Deck current = GetDeck(autoCurrentDeck);
        if (current.Source == null) return;
        double duration = current.Source.TotalTime.TotalSeconds;
        double position = GetDeckPosition(autoCurrentDeck);
        double remaining = duration - position;
        bool adDue = !autoCurrentIsAd && autoAdvertisements.Count > 0 && DateTime.UtcNow >= autoNextAdAt;
        TrackProfile currentProfile = GetTrackProfile(current.Path);
        double fadeWindow = autoCurrentIsAd || adDue ? 1.75 : SmartTransitionLength(currentProfile);
        if (remaining <= fadeWindow)
        {
            autoNextIsAd = adDue;
            string next = adDue ? NextAdvertisement() : SelectSmartTrack(current.Path);
            autoNextDeck = 1 - autoCurrentDeck;
            LoadDeck(autoNextDeck, next);
            SetAutoGains(autoCurrentDeck == 0 ? 1.0 : 0.0, autoCurrentDeck == 1 ? 1.0 : 0.0);
            GetDeck(autoNextDeck).Provider.Volume = 0.0f;
            GetDeck(autoNextDeck).StreamProvider.Volume = 0.0f;
            StartDeck(autoNextDeck, true, false);
            autoTransitionStart = DateTime.UtcNow.Subtract(TimeSpan.FromSeconds(Math.Max(0, fadeWindow - remaining)));
            autoTransitionLength = fadeWindow;
            autoTransition = true;
        }
        }
    }

    public void StopAll()
    {
        lock (gate)
        {
        StopAutoDj();
        StopMicrophone();
        StopDeck(0);
        StopDeck(1);
        if (output != null)
        {
            try { output.Stop(); } catch { }
        }
        }
    }

    private string CurrentDeckTitle()
    {
        if (autoDj)
        {
            Deck autoDeck = decks[autoCurrentDeck];
            string title = String.IsNullOrEmpty(autoDeck.Path) ? "Nothing playing" : Path.GetFileNameWithoutExtension(autoDeck.Path);
            return autoCurrentIsAd ? "ADVERTISEMENT · " + title : title;
        }
        List<string> titles = new List<string>();
        for (int i = 0; i < decks.Length; i++)
            if (decks[i].OnAir && !String.IsNullOrEmpty(decks[i].Path))
                titles.Add(Path.GetFileNameWithoutExtension(decks[i].Path));
        if (titles.Count == 0) return "Nothing playing";
        return String.Join(" + ", titles.ToArray());
    }

    private string NextAdvertisement()
    {
        if (autoAdBag.Count == 0)
        {
            autoAdBag.AddRange(autoAdvertisements);
            for (int i = autoAdBag.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                string tmp = autoAdBag[i]; autoAdBag[i] = autoAdBag[j]; autoAdBag[j] = tmp;
            }
        }
        string path = autoAdBag[0];
        autoAdBag.RemoveAt(0);
        return path;
    }

    private double NextAdDelaySeconds()
    {
        if (!autoRandomAdTiming) return autoAdIntervalSeconds;
        return autoAdIntervalSeconds * (0.65 + random.NextDouble() * 0.70);
    }

    private string SelectSmartTrack(string currentPath)
    {
        if (autoBag.Count == 0)
        {
            autoBag.AddRange(autoTracks);
            if (autoBag.Count > 1)
            {
                for (int i = autoBag.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    string tmp = autoBag[i]; autoBag[i] = autoBag[j]; autoBag[j] = tmp;
                }
                if (!String.IsNullOrEmpty(autoLastTrack) && String.Equals(autoBag[0], autoLastTrack, StringComparison.OrdinalIgnoreCase))
                {
                    string tmp = autoBag[0]; autoBag[0] = autoBag[autoBag.Count - 1]; autoBag[autoBag.Count - 1] = tmp;
                }
            }
        }
        if (autoBag.Count == 0) throw new InvalidOperationException("AutoDJ has no available music tracks.");

        TrackProfile currentProfile = String.IsNullOrEmpty(currentPath) ? null : GetTrackProfile(currentPath);
        int bestIndex = 0;
        double bestScore = Double.MaxValue;
        for (int i = 0; i < autoBag.Count; i++)
        {
            TrackProfile candidate = GetTrackProfile(autoBag[i]);
            double score = random.NextDouble() * 0.08;
            if (currentProfile != null)
            {
                if (currentProfile.Bpm > 0 && candidate.Bpm > 0)
                {
                    double ratio = candidate.Bpm / currentProfile.Bpm;
                    double bpmDistance = Math.Min(Math.Abs(ratio - 1.0), Math.Min(Math.Abs(ratio * 2.0 - 1.0), Math.Abs(ratio * 0.5 - 1.0)));
                    score += bpmDistance * 4.0;
                }
                score += Math.Abs(candidate.LoudnessDb - currentProfile.LoudnessDb) * 0.025;
            }
            if (score < bestScore) { bestScore = score; bestIndex = i; }
        }
        string selected = autoBag[bestIndex];
        autoBag.RemoveAt(bestIndex);
        autoLastTrack = selected;
        return selected;
    }

    private TrackProfile GetTrackProfile(string path)
    {
        TrackProfile profile;
        if (trackProfiles.TryGetValue(path, out profile)) return profile;
        profile = new TrackProfile();
        WaveStream source = null;
        try
        {
            VolumeSampleProvider provider = CreateDeckProvider(path, out source);
            float[] chunk = new float[882];
            List<double> envelope = new List<double>();
            double squareSum = 0;
            long valueCount = 0;
            double previous = 0;
            int sampleLimit = SampleRate * 2 * 12;
            int samplesRead = 0;
            while (samplesRead < sampleLimit)
            {
                int wanted = Math.Min(chunk.Length, sampleLimit - samplesRead);
                int read = provider.Read(chunk, 0, wanted);
                if (read <= 0) break;
                double blockSquare = 0;
                for (int i = 0; i < read; i++)
                {
                    double value = chunk[i];
                    squareSum += value * value;
                    blockSquare += value * value;
                }
                double rms = Math.Sqrt(blockSquare / Math.Max(1, read));
                envelope.Add(Math.Max(0, rms - previous));
                previous = rms;
                valueCount += read;
                samplesRead += read;
            }
            double wholeRms = Math.Sqrt(squareSum / Math.Max(1, valueCount));
            profile.LoudnessDb = 20.0 * Math.Log10(Math.Max(0.00001, wholeRms));
            if (envelope.Count > 100)
            {
                double mean = 0;
                foreach (double value in envelope) mean += value;
                mean /= envelope.Count;
                double bestCorrelation = 0;
                int bestLag = 0;
                for (int lag = 30; lag <= 100 && lag < envelope.Count / 2; lag++)
                {
                    double xy = 0, xx = 0, yy = 0;
                    for (int i = lag; i < envelope.Count; i++)
                    {
                        double x = envelope[i] - mean;
                        double y = envelope[i - lag] - mean;
                        xy += x * y; xx += x * x; yy += y * y;
                    }
                    double correlation = xy / Math.Sqrt(Math.Max(0.000000001, xx * yy));
                    if (correlation > bestCorrelation) { bestCorrelation = correlation; bestLag = lag; }
                }
                if (bestLag > 0 && bestCorrelation > 0.08) profile.Bpm = 6000.0 / bestLag;
            }
        }
        catch { }
        finally { if (source != null) try { source.Dispose(); } catch { } }
        trackProfiles[path] = profile;
        return profile;
    }

    private static double SmartTransitionLength(TrackProfile profile)
    {
        if (profile == null || profile.Bpm < 50 || profile.Bpm > 200) return 10.0;
        double eightBars = 32.0 * 60.0 / profile.Bpm;
        return Math.Max(8.0, Math.Min(16.0, eightBars));
    }

    private void ApplyGains()
    {
        lock (gate)
        {
        if (autoDj) return;
        double angle = crossfader / 100.0 * Math.PI / 2.0;
        float gainA = (float)Math.Cos(angle) * decks[0].Gain;
        float gainB = (float)Math.Sin(angle) * decks[1].Gain;
        if (decks[0].Provider != null) decks[0].Provider.Volume = gainA;
        if (decks[1].Provider != null) decks[1].Provider.Volume = gainB;
        if (decks[0].StreamProvider != null) decks[0].StreamProvider.Volume = gainA;
        if (decks[1].StreamProvider != null) decks[1].StreamProvider.Volume = gainB;
        }
    }

    private static BufferedWaveProvider CreateMicrophoneBuffer(WaveFormat format)
    {
        BufferedWaveProvider buffer = new BufferedWaveProvider(format);
        buffer.BufferDuration = TimeSpan.FromSeconds(1);
        buffer.DiscardOnBufferOverflow = true;
        return buffer;
    }

    private static VolumeSampleProvider CreateDeckProvider(string path, out WaveStream source)
    {
        ISampleProvider samples;
        try
        {
            AudioFileReader reader = new AudioFileReader(path);
            source = reader;
            samples = reader;
        }
        catch
        {
            MediaFoundationReader reader = new MediaFoundationReader(path);
            source = reader;
            samples = WaveExtensionMethods.ToSampleProvider(reader);
        }
        if (samples.WaveFormat.SampleRate != SampleRate)
            samples = new WdlResamplingSampleProvider(samples, SampleRate);
        if (samples.WaveFormat.Channels != 2)
            samples = new StereoAdapterSampleProvider(samples);
        return new VolumeSampleProvider(samples);
    }

    private void SetAutoGains(double left, double right)
    {
        lock (gate)
        {
        if (decks[0].Provider != null) decks[0].Provider.Volume = (float)Math.Max(0, left) * decks[0].Gain;
        if (decks[1].Provider != null) decks[1].Provider.Volume = (float)Math.Max(0, right) * decks[1].Gain;
        if (decks[0].StreamProvider != null) decks[0].StreamProvider.Volume = (float)Math.Max(0, left) * decks[0].Gain;
        if (decks[1].StreamProvider != null) decks[1].StreamProvider.Volume = (float)Math.Max(0, right) * decks[1].Gain;
        }
    }

    private void EnsureOutput()
    {
        if (output == null)
        {
            output = new WaveOutEvent();
            output.DesiredLatency = 120;
            output.NumberOfBuffers = 3;
            output.DeviceNumber = outputDeviceNumber;
            output.Init(WaveExtensionMethods.ToWaveProvider16(localOutput));
        }
    }

    private void RemoveProvider(Deck d)
    {
        lock (gate)
        {
        if (d.Provider != null)
        {
            try { monitorMixer.RemoveMixerInput(d.Provider); } catch { }
        }
        if (d.StreamProvider != null)
        {
            try { streamMixer.RemoveMixerInput(d.StreamProvider); } catch { }
        }
        d.Playing = false;
        d.OnAir = false;
        if (d.Source != null)
        {
            WaveStream old = d.Source;
            WaveStream oldStream = d.StreamSource;
            d.Source = null;
            d.StreamSource = null;
            d.Provider = null;
            d.StreamProvider = null;
            try { old.Dispose(); } catch { }
            if (oldStream != null) try { oldStream.Dispose(); } catch { }
        }
        }
    }

    private Deck GetDeck(int index)
    {
        if (index < 0 || index > 1) throw new ArgumentOutOfRangeException("index");
        return decks[index];
    }

    public void Dispose()
    {
        StopAll();
        StopMicrophone();
        StopBroadcast();
        for (int i = 0; i < decks.Length; i++) RemoveProvider(decks[i]);
        if (output != null) { try { output.Dispose(); } catch { } output = null; }
    }

    private sealed class Deck
    {
        public WaveStream Source;
        public WaveStream StreamSource;
        public VolumeSampleProvider Provider;
        public VolumeSampleProvider StreamProvider;
        public string Path = String.Empty;
        public bool Playing;
        public bool OnAir;
        public double CuePosition;
        public double[] HotCues = new double[4];
        public bool[] HotCueSet = new bool[4];
        public float Gain = 1.0f;
    }

    private sealed class TrackProfile
    {
        public double Bpm;
        public double LoudnessDb;
    }
}

internal sealed class StereoAdapterSampleProvider : ISampleProvider
{
    private readonly ISampleProvider source;
    private readonly int inputChannels;
    private float[] scratch = new float[8192];
    private readonly WaveFormat format;

    public StereoAdapterSampleProvider(ISampleProvider source)
    {
        this.source = source;
        inputChannels = source.WaveFormat.Channels;
        format = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, 2);
    }

    public WaveFormat WaveFormat { get { return format; } }

    public int Read(float[] buffer, int offset, int count)
    {
        int framesNeeded = count / 2;
        int inputNeeded = framesNeeded * inputChannels;
        if (scratch.Length < inputNeeded) scratch = new float[inputNeeded];
        int read = source.Read(scratch, 0, inputNeeded);
        int frames = read / inputChannels;
        for (int i = 0; i < frames; i++)
        {
            float left = scratch[i * inputChannels];
            float right = inputChannels == 1 ? left : scratch[i * inputChannels + 1];
            buffer[offset + i * 2] = left;
            buffer[offset + i * 2 + 1] = right;
        }
        return frames * 2;
    }
}

internal sealed class DualBusSampleProvider : ISampleProvider
{
    private readonly ISampleProvider monitor;
    private readonly ISampleProvider stream;
    private readonly object readGate;
    private readonly object encoderGate = new object();
    private LameMp3Encoder encoder;
    private float[] streamBuffer = new float[8192];
    private string lastError = String.Empty;
    private volatile float bass;
    private volatile float mid;
    private volatile float treble;
    private volatile bool enhancer;
    private volatile bool spatialBass;
    private readonly float[][] monitorLow = new float[2][] { new float[2], new float[2] };
    private readonly float[][] monitorHigh = new float[2][] { new float[2], new float[2] };
    private readonly float[][] streamLow = new float[2][] { new float[2], new float[2] };
    private readonly float[][] streamHigh = new float[2][] { new float[2], new float[2] };
    private readonly WaveFormat format;

    public DualBusSampleProvider(ISampleProvider monitor, ISampleProvider stream, object readGate)
    {
        this.monitor = monitor;
        this.stream = stream;
        this.readGate = readGate;
        format = monitor.WaveFormat;
        if (!format.Equals(stream.WaveFormat)) throw new ArgumentException("The monitor and stream audio formats must match.");
    }

    public WaveFormat WaveFormat { get { return format; } }
    public string LastError { get { return lastError; } }

    public void SetEncoder(LameMp3Encoder value)
    {
        lock (encoderGate) encoder = value;
        lastError = String.Empty;
    }

    public void SetEffects(float bassPercent, float midPercent, float treblePercent, bool useEnhancer, bool useSpatialBass)
    {
        bass = bassPercent;
        mid = midPercent;
        treble = treblePercent;
        enhancer = useEnhancer;
        spatialBass = useSpatialBass;
    }

    public int Read(float[] buffer, int offset, int count)
    {
        int monitorRead;
        int streamRead;
        lock (readGate)
        {
            monitorRead = monitor.Read(buffer, offset, count);
            if (streamBuffer.Length < count) streamBuffer = new float[count];
            streamRead = stream.Read(streamBuffer, 0, count);
        }
        int samples = Math.Min(monitorRead, streamRead);
        if (samples <= 0) return monitorRead;

        ApplyEffects(buffer, offset, samples, monitorLow, monitorHigh);
        ApplyEffects(streamBuffer, 0, samples, streamLow, streamHigh);
        lock (encoderGate)
        {
            if (encoder != null)
            {
                try { encoder.Write(streamBuffer, 0, samples); }
                catch (Exception ex) { lastError = ex.Message; encoder = null; }
            }
        }
        // Local monitoring and on-air streaming have independent output paths.
        return monitorRead;
    }

    private static float LimitLocalMix(float value)
    {
        float magnitude = Math.Abs(value);
        if (magnitude <= 0.85f) return value;
        float limited = 0.85f + 0.15f * (1.0f - (float)Math.Exp(-(magnitude - 0.85f) / 0.15f));
        return Math.Sign(value) * limited;
    }

    private void ApplyEffects(float[] data, int offset, int count, float[][] lowState, float[][] highState)
    {
        float bassGain = Math.Max(0.1f, 1.0f + bass * 1.5f + (spatialBass ? 0.8f : 0.0f));
        float midGain = Math.Max(0.1f, 1.0f + mid * 1.25f);
        float trebleGain = Math.Max(0.1f, 1.0f + treble * 1.5f);
        float lowAlpha = 0.045f;
        float highAlpha = 0.72f;
        float width = spatialBass ? 1.3f : 1.0f;
        for (int i = 0; i + 1 < count; i += 2)
        {
            float left = ProcessSample(data[offset + i], 0, bassGain, midGain, trebleGain, lowAlpha, highAlpha, lowState, highState);
            float right = ProcessSample(data[offset + i + 1], 1, bassGain, midGain, trebleGain, lowAlpha, highAlpha, lowState, highState);
            if (spatialBass)
            {
                float midValue = (left + right) * 0.5f;
                float side = (left - right) * 0.5f * width;
                left = midValue + side;
                right = midValue - side;
            }
            data[offset + i] = Limit(left);
            data[offset + i + 1] = Limit(right);
        }
    }

    private float ProcessSample(float input, int channel, float bassGain, float midGain, float trebleGain,
        float lowAlpha, float highAlpha, float[][] lowState, float[][] highState)
    {
        float low = lowState[channel][0] += lowAlpha * (input - lowState[channel][0]);
        float highLow = highState[channel][0] += highAlpha * (input - highState[channel][0]);
        float high = input - highLow;
        float middle = input - low - high;
        float result = input + low * (bassGain - 1.0f) + middle * (midGain - 1.0f) + high * (trebleGain - 1.0f);
        if (enhancer)
        {
            float magnitude = Math.Abs(result);
            if (magnitude > 0.72f) result = Math.Sign(result) * (0.72f + (magnitude - 0.72f) * 0.45f);
        }
        return result;
    }

    private static float Limit(float value)
    {
        if (value > 1.0f) return 1.0f;
        if (value < -1.0f) return -1.0f;
        return value;
    }
}

internal sealed class LameMp3Encoder : IDisposable
{
    private IntPtr handle;
    private readonly OrthodoxRadioCastStreamServer server;
    private readonly short[] pcm = new short[16384];
    private readonly byte[] mp3 = new byte[16384];
    private volatile float volume = 1.0f;

    public LameMp3Encoder(OrthodoxRadioCastStreamServer server)
    {
        this.server = server;
        handle = NativeMethods.LameInit();
        if (handle == IntPtr.Zero) throw new InvalidOperationException("The bundled MP3 encoder could not start.");
        int result = NativeMethods.LameSetInSampleRate(handle, 44100);
        if (result < 0) throw new InvalidOperationException("The bundled MP3 encoder could not set its audio rate.");
        NativeMethods.LameSetChannels(handle, 2);
        NativeMethods.LameSetBitrate(handle, 128);
        NativeMethods.LameSetQuality(handle, 3);
        if (NativeMethods.LameInitParams(handle) < 0) throw new InvalidOperationException("The bundled MP3 encoder could not initialize.");
    }

    public void SetVolume(float value)
    {
        volume = Math.Max(0.0f, Math.Min(1.0f, value));
    }

    public void Write(float[] samples, int offset, int count)
    {
        if (handle == IntPtr.Zero || count < 2) return;
        int cursor = offset;
        int end = offset + count;
        while (cursor + 1 < end)
        {
            int length = Math.Min(pcm.Length, end - cursor);
            length -= length % 2;
            if (length < 2) break;
            float gain = volume;
            for (int i = 0; i < length; i++)
            {
                float value = samples[cursor + i] * gain;
                if (value > 1.0f) value = 1.0f;
                if (value < -1.0f) value = -1.0f;
                pcm[i] = (short)(value * 32767.0f);
            }
            int encoded = NativeMethods.LameEncodeInterleaved(handle, pcm, length / 2, mp3, mp3.Length);
            if (encoded > 0) server.Broadcast(mp3, encoded);
            else if (encoded < 0) throw new InvalidOperationException("The bundled MP3 encoder could not encode audio.");
            cursor += length;
        }
    }

    public void Dispose()
    {
        if (handle == IntPtr.Zero) return;
        try
        {
            int length = NativeMethods.LameFlush(handle, mp3, mp3.Length);
            if (length > 0) server.Broadcast(mp3, length);
        }
        catch { }
        try { NativeMethods.LameClose(handle); } catch { }
        handle = IntPtr.Zero;
    }
}

internal static class NativeMethods
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern bool SetDllDirectory(string path);

    [DllImport("libmp3lame.dll", EntryPoint = "lame_init", CallingConvention = CallingConvention.Cdecl)]
    internal static extern IntPtr LameInit();
    [DllImport("libmp3lame.dll", EntryPoint = "lame_set_in_samplerate", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int LameSetInSampleRate(IntPtr handle, int rate);
    [DllImport("libmp3lame.dll", EntryPoint = "lame_set_num_channels", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int LameSetChannels(IntPtr handle, int channels);
    [DllImport("libmp3lame.dll", EntryPoint = "lame_set_brate", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int LameSetBitrate(IntPtr handle, int bitrate);
    [DllImport("libmp3lame.dll", EntryPoint = "lame_set_quality", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int LameSetQuality(IntPtr handle, int quality);
    [DllImport("libmp3lame.dll", EntryPoint = "lame_init_params", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int LameInitParams(IntPtr handle);
    [DllImport("libmp3lame.dll", EntryPoint = "lame_encode_buffer_interleaved", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int LameEncodeInterleaved(IntPtr handle, [In] short[] pcm, int samplesPerChannel, [Out] byte[] mp3Buffer, int bufferSize);
    [DllImport("libmp3lame.dll", EntryPoint = "lame_encode_flush", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int LameFlush(IntPtr handle, [Out] byte[] mp3Buffer, int bufferSize);
    [DllImport("libmp3lame.dll", EntryPoint = "lame_close", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int LameClose(IntPtr handle);
}

internal sealed class OrthodoxRadioCastStreamServer
{
    private readonly object gate = new object();
    private readonly List<StreamClient> clients = new List<StreamClient>();
    private readonly Queue<byte[]> history = new Queue<byte[]>();
    private TcpListener listener;
    private Thread acceptThread;
    private volatile bool running;
    private string station = "My Radio";
    private string nowPlaying = "Nothing playing";
    private int port;

    public bool IsRunning { get { return running; } }
    public int ListenerCount { get { lock (gate) return clients.Count; } }
    public string NowPlaying { get { lock (gate) return nowPlaying; } }

    public void Start(int listenPort, string stationName)
    {
        lock (gate)
        {
            if (running) return;
            port = listenPort;
            station = String.IsNullOrWhiteSpace(stationName) ? "My Radio" : stationName.Trim();
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start(64);
            running = true;
            acceptThread = new Thread(AcceptLoop);
            acceptThread.IsBackground = true;
            acceptThread.Name = "Orthodox Radio Cast listener server";
            acceptThread.Start();
        }
    }

    public void SetStation(string name)
    {
        lock (gate) station = String.IsNullOrWhiteSpace(name) ? "My Radio" : name.Trim();
    }

    public void SetNowPlaying(string title)
    {
        lock (gate) nowPlaying = String.IsNullOrWhiteSpace(title) ? "Nothing playing" : title;
    }

    private void AcceptLoop()
    {
        while (running)
        {
            try
            {
                TcpClient client = listener.AcceptTcpClient();
                client.NoDelay = true;
                ThreadPool.QueueUserWorkItem(delegate { HandleClient(client); });
            }
            catch
            {
                if (running) Thread.Sleep(100);
            }
        }
    }

    private void HandleClient(TcpClient client)
    {
        NetworkStream stream = null;
        try
        {
            stream = client.GetStream();
            StringBuilder headers = new StringBuilder();
            int previous = 0;
            int current;
            while (headers.Length < 8192 && (current = stream.ReadByte()) >= 0)
            {
                headers.Append((char)current);
                if (previous == 13 && current == 10 && headers.Length >= 4 && headers.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal)) break;
                previous = current;
            }
            string text = headers.ToString();
            string[] lines = text.Split(new string[] { "\r\n" }, StringSplitOptions.None);
            string request = lines.Length > 0 ? lines[0] : String.Empty;
            string path = "/";
            string[] parts = request.Split(' ');
            if (parts.Length > 1) path = parts[1].Split('?')[0];
            if (path == "/radio.m3u" || path == "/listen.m3u")
            {
                string stationCopy;
                lock (gate) stationCopy = station;
                string streamUrl = BuildStreamUrl(lines);
                string playlist = "#EXTM3U\r\n#EXTINF:-1," + HeaderSafe(stationCopy) + "\r\n" + streamUrl + "\r\n";
                WriteHttpResponse(stream, "200 OK", "audio/x-mpegurl; charset=utf-8", playlist,
                    "Content-Disposition: attachment; filename=\"OrthodoxRadioCast.m3u\"\r\n");
                return;
            }
            if (path == "/radio.mp3" || path == "/live")
            {
                string stationCopy;
                lock (gate) stationCopy = station;
                string response = "HTTP/1.0 200 OK\r\nContent-Type: audio/mpeg\r\nCache-Control: no-cache, no-store\r\nPragma: no-cache\r\nConnection: close\r\nicy-name: " + HeaderSafe(stationCopy) + "\r\nicy-br: 128\r\nAccess-Control-Allow-Origin: *\r\n\r\n";
                byte[] bytes = Encoding.ASCII.GetBytes(response);
                stream.Write(bytes, 0, bytes.Length);
                StreamClient streamClient = new StreamClient(client, stream, RemoveClient);
                lock (gate)
                {
                    if (!running) { streamClient.Close(); return; }
                    foreach (byte[] chunk in history) streamClient.QueueChunk(chunk);
                    clients.Add(streamClient);
                }
                streamClient.Start();
                return;
            }
            if (path == "/status.json")
            {
                string stationCopy, titleCopy;
                int count;
                lock (gate) { stationCopy = station; titleCopy = nowPlaying; count = clients.Count; }
                string json = "{\"station\":\"" + JsonSafe(stationCopy) + "\",\"nowPlaying\":\"" + JsonSafe(titleCopy) + "\",\"listeners\":" + count.ToString(CultureInfo.InvariantCulture) + "}";
                WriteHttpResponse(stream, "200 OK", "application/json; charset=utf-8", json);
            }
            else
            {
                string page;
                lock (gate)
                {
                    page = BuildListenerPage(station, nowPlaying, clients.Count);
                }
                WriteHttpResponse(stream, "200 OK", "text/html; charset=utf-8", page);
            }
        }
        catch { try { client.Close(); } catch { } }
    }

    private string BuildStreamUrl(string[] requestLines)
    {
        string host = String.Empty;
        if (requestLines != null)
        {
            foreach (string line in requestLines)
            {
                if (line.StartsWith("Host:", StringComparison.OrdinalIgnoreCase))
                {
                    host = line.Substring(5).Trim();
                    break;
                }
            }
        }
        Uri parsed;
        if (String.IsNullOrWhiteSpace(host) || !Uri.TryCreate("http://" + host, UriKind.Absolute, out parsed) ||
            String.IsNullOrWhiteSpace(parsed.Host) || !String.IsNullOrEmpty(parsed.UserInfo) || parsed.AbsolutePath != "/")
            host = "localhost:" + port.ToString(CultureInfo.InvariantCulture);
        else host = parsed.Authority;
        return "http://" + host + "/radio.mp3";
    }

    private static string BuildListenerPage(string stationName, string nowPlaying, int listeners)
    {
        string html = @"<!doctype html>
<html lang='en'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><title>__STATION__ · Orthodox Radio Cast</title>
<style>
*{box-sizing:border-box}html,body{height:100%;margin:0}body{overflow:hidden;background:#050512;color:#f8fbff;font:16px 'Segoe UI',Arial,sans-serif}.stage{position:fixed;inset:0;background:radial-gradient(ellipse at center,#141535 0%,#08091c 48%,#03040b 100%)}canvas{position:absolute;inset:0;width:100%;height:100%}.shade{position:absolute;inset:0;background:linear-gradient(180deg,rgba(3,4,12,.12),rgba(3,4,12,.42) 65%,rgba(3,4,12,.88))}.brand{position:absolute;left:28px;top:24px;letter-spacing:.22em;font-size:12px;font-weight:700;color:#c5d5ff}.brand span{color:#64f4d2;margin-left:12px}.card{position:relative;width:min(680px,calc(100vw - 32px));margin:15vh auto 0;padding:32px;border:1px solid rgba(166,198,255,.25);border-radius:26px;background:rgba(9,12,30,.76);backdrop-filter:blur(18px);box-shadow:0 24px 90px rgba(0,0,0,.45)}.eyebrow{font-size:11px;letter-spacing:.18em;text-transform:uppercase;color:#7df6db}.live{display:inline-flex;align-items:center;gap:8px;margin-bottom:12px}.dot{width:9px;height:9px;border-radius:50%;background:#ff4d7d;box-shadow:0 0 16px #ff4d7d;animation:blink 1.4s infinite}@keyframes blink{50%{opacity:.35}}h1{font-size:clamp(28px,5vw,46px);line-height:1.04;margin:0 0 10px;overflow-wrap:anywhere}.track{font-size:17px;color:#c9d4f4;margin:0 0 16px;min-height:25px}audio{width:100%;margin:4px 0 18px;filter:hue-rotate(95deg)}.actions{display:flex;flex-wrap:wrap;gap:10px;margin:2px 0 18px}.actions a,.actions button{border:1px solid rgba(139,245,219,.35);border-radius:12px;padding:11px 15px;background:rgba(65,226,194,.13);color:#eafffb;text-decoration:none;font:600 14px 'Segoe UI',Arial;cursor:pointer}.actions a:hover,.actions button:hover{background:rgba(65,226,194,.26)}.m3u{padding:10px 12px;border-radius:10px;background:rgba(255,255,255,.06);color:#bdc9e6;font-size:13px;overflow-wrap:anywhere}.foot{display:flex;justify-content:space-between;gap:14px;color:#8492b5;font-size:13px;margin-top:16px}.tip{font-size:12px;color:#8794b5;margin:12px 0 0}@media(max-width:600px){.card{margin-top:12vh;padding:23px}.brand{left:18px;top:18px}.foot{flex-direction:column;gap:4px}}
</style></head><body><div class='stage'><canvas id='scope' aria-hidden='true'></canvas><div class='shade'></div><div class='brand'>ORTHODOX RADIO CAST<span>LIVE VISUALIZER</span></div></div>
<main class='card'><div class='live eyebrow'><i class='dot'></i> LIVE RADIO</div><h1>__STATION__</h1><p class='track' id='track'>__TRACK__</p><audio id='player' controls autoplay preload='none' src='/radio.mp3'></audio>
<div class='actions'><a href='/radio.m3u' download='OrthodoxRadioCast.m3u'>Download M3U playlist</a><button id='copyM3u' type='button'>Copy M3U URL</button></div><div class='m3u' id='m3uUrl'></div>
<div class='foot'><span><b id='listeners'>__LISTENERS__</b> listeners · Orthodox Radio Cast</span><span id='copyState'>Your station, live</span></div><p class='tip'>The shapes and colors react to the music. Press play if your browser blocks autoplay.</p></main>
<script>
const audio=document.getElementById('player'),canvas=document.getElementById('scope'),ctx=canvas.getContext('2d');let analyser=null,audioContext=null,source=null,frequency=null,wave=null;
function attachAudio(){try{if(!audioContext){const AC=window.AudioContext||window.webkitAudioContext;if(!AC)return;audioContext=new AC();analyser=audioContext.createAnalyser();analyser.fftSize=2048;analyser.smoothingTimeConstant=.82;source=audioContext.createMediaElementSource(audio);source.connect(analyser);analyser.connect(audioContext.destination);frequency=new Uint8Array(analyser.frequencyBinCount);wave=new Uint8Array(analyser.fftSize)}if(audioContext.state==='suspended')audioContext.resume()}catch(e){}}
audio.addEventListener('play',attachAudio);
let width=0,height=0,ratio=1;function resize(){ratio=Math.min(window.devicePixelRatio||1,2);width=window.innerWidth;height=window.innerHeight;canvas.width=Math.floor(width*ratio);canvas.height=Math.floor(height*ratio);ctx.setTransform(ratio,0,0,ratio,0,0)}window.addEventListener('resize',resize);resize();
function frame(time){requestAnimationFrame(frame);let energy=.12,bass=.08,mid=.06;if(analyser){analyser.getByteFrequencyData(frequency);analyser.getByteTimeDomainData(wave);let sum=0;for(let i=0;i<frequency.length;i++)sum+=frequency[i];energy=sum/(frequency.length*255);let b=0,m=0;for(let i=1;i<20;i++)b+=frequency[i];for(let i=20;i<110;i++)m+=frequency[i];bass=b/(19*255);mid=m/(90*255)}const pulse=.05*Math.sin(time*.0017)+energy*.42;const hue=(time*.022+bass*150)%360;ctx.clearRect(0,0,width,height);const glow=ctx.createRadialGradient(width*.5,height*.46,10,width*.5,height*.46,Math.max(width,height)*.72);glow.addColorStop(0,'hsla('+hue+',75%,28%,.38)');glow.addColorStop(.55,'hsla('+(hue+65)+',80%,17%,.22)');glow.addColorStop(1,'rgba(2,3,12,.06)');ctx.fillStyle=glow;ctx.fillRect(0,0,width,height);ctx.save();ctx.translate(width/2,height*.48);ctx.globalCompositeOperation='screen';const layers=5,points=180;for(let layer=0;layer<layers;layer++){ctx.beginPath();for(let i=0;i<=points;i++){const angle=i/points*Math.PI*2;const bin=analyser?frequency[Math.min(frequency.length-1,Math.floor(i/points*frequency.length*.42))]/255:0;const wobble=Math.sin(angle*(3+layer)+time*.0012+layer)*9;const radius=Math.min(Math.min(width,height)*.43,65+layer*34+pulse*100+bin*92+wobble);const x=Math.cos(angle)*radius*(1+layer*.025);const y=Math.sin(angle)*radius*(.68+mid*.28);if(i===0)ctx.moveTo(x,y);else ctx.lineTo(x,y)}ctx.closePath();ctx.lineWidth=1.2+energy*3;ctx.strokeStyle='hsla('+(hue+layer*57)+',100%,'+(62+layer*3)+'%,.78)';ctx.shadowColor='hsla('+(hue+layer*57)+',100%,60%,.9)';ctx.shadowBlur=12+energy*28;ctx.stroke()}ctx.beginPath();const core=22+pulse*38;ctx.arc(0,0,core,0,Math.PI*2);const coreGlow=ctx.createRadialGradient(0,0,2,0,0,core*2.7);coreGlow.addColorStop(0,'hsla('+(hue+130)+',100%,85%,.9)');coreGlow.addColorStop(.25,'hsla('+hue+',100%,65%,.5)');coreGlow.addColorStop(1,'hsla('+hue+',100%,50%,0)');ctx.fillStyle=coreGlow;ctx.fill();ctx.restore();ctx.globalCompositeOperation='source-over';const bars=Math.max(24,Math.floor(width/12));for(let i=0;i<bars;i++){let level=analyser?frequency[Math.min(frequency.length-1,Math.floor(i/bars*frequency.length*.48))]/255:0;let barHeight=4+level*height*.11+energy*height*.035;let x=i*width/bars;ctx.fillStyle='hsla('+(hue+i*2.1)+',95%,65%,'+(.18+level*.62)+')';ctx.fillRect(x,height-barHeight,width/bars*.52,barHeight)}}requestAnimationFrame(frame);
const m3uUrl=location.origin+'/radio.m3u';document.getElementById('m3uUrl').textContent=m3uUrl;document.getElementById('copyM3u').addEventListener('click',async()=>{const state=document.getElementById('copyState');try{if(navigator.clipboard&&navigator.clipboard.writeText)await navigator.clipboard.writeText(m3uUrl);else{const input=document.createElement('textarea');input.value=m3uUrl;document.body.appendChild(input);input.select();document.execCommand('copy');input.remove()}state.textContent='M3U URL copied'}catch(e){state.textContent='Copy this M3U URL above'}});
setInterval(()=>fetch('/status.json').then(r=>r.json()).then(s=>{document.getElementById('track').textContent=s.nowPlaying;document.getElementById('listeners').textContent=s.listeners}).catch(()=>{}),3000);
</script></body></html>";
        return html.Replace("__STATION__", HtmlSafe(stationName)).Replace("__TRACK__", HtmlSafe(nowPlaying))
            .Replace("__LISTENERS__", listeners.ToString(CultureInfo.InvariantCulture));
    }

    private static void WriteHttpResponse(NetworkStream stream, string status, string contentType, string body, string extraHeaders = "")
    {
        byte[] content = Encoding.UTF8.GetBytes(body);
        string header = "HTTP/1.1 " + status + "\r\nContent-Type: " + contentType + "\r\nContent-Length: " + content.Length.ToString(CultureInfo.InvariantCulture) + "\r\n" + extraHeaders + "Connection: close\r\nAccess-Control-Allow-Origin: *\r\n\r\n";
        byte[] h = Encoding.ASCII.GetBytes(header);
        stream.Write(h, 0, h.Length);
        stream.Write(content, 0, content.Length);
    }

    public void Broadcast(byte[] data, int length)
    {
        if (!running || data == null || length <= 0) return;
        byte[] chunk = new byte[length];
        Buffer.BlockCopy(data, 0, chunk, 0, length);
        lock (gate)
        {
            history.Enqueue(chunk);
            while (history.Count > 10) history.Dequeue();
            for (int i = clients.Count - 1; i >= 0; i--)
            {
                if (!clients[i].QueueChunk(chunk))
                {
                    clients[i].Close();
                    clients.RemoveAt(i);
                }
            }
        }
    }

    private void RemoveClient(StreamClient client)
    {
        lock (gate) clients.Remove(client);
    }

    public void Stop()
    {
        running = false;
        try { if (listener != null) listener.Stop(); } catch { }
        lock (gate)
        {
            foreach (StreamClient client in clients.ToArray()) client.Close();
            clients.Clear();
            history.Clear();
        }
    }

    private static string HeaderSafe(string value)
    {
        return (value ?? String.Empty).Replace("\r", " ").Replace("\n", " ");
    }

    private static string JsonSafe(string value)
    {
        return (value ?? String.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
    }

    private static string HtmlSafe(string value)
    {
        return (value ?? String.Empty).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");
    }

    private sealed class StreamClient
    {
        private readonly TcpClient client;
        private readonly NetworkStream stream;
        private readonly Action<StreamClient> onClose;
        private readonly BlockingCollection<byte[]> queue = new BlockingCollection<byte[]>(16);
        private readonly object closeGate = new object();
        private volatile bool closed;

        public StreamClient(TcpClient client, NetworkStream stream, Action<StreamClient> onClose)
        {
            this.client = client; this.stream = stream; this.onClose = onClose;
            try { client.SendTimeout = 2000; client.ReceiveTimeout = 2000; } catch { }
        }

        public void Start()
        {
            Thread sender = new Thread(SendLoop);
            sender.IsBackground = true;
            sender.Name = "Orthodox Radio Cast listener output";
            sender.Start();
        }

        public bool QueueChunk(byte[] chunk)
        {
            if (closed) return false;
            try { return queue.TryAdd(chunk); }
            catch (ObjectDisposedException) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        private void SendLoop()
        {
            try
            {
                foreach (byte[] chunk in queue.GetConsumingEnumerable()) stream.Write(chunk, 0, chunk.Length);
            }
            catch { }
            finally { Close(); }
        }

        public void Close()
        {
            lock (closeGate)
            {
                if (closed) return;
                closed = true;
                try { queue.CompleteAdding(); } catch { }
                try { client.Close(); } catch { }
            }
            if (onClose != null) onClose(this);
        }
    }
}
