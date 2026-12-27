using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using OpenTK.Audio.OpenAL;
using LateAgain.Scene;
using LateAgain.UI;

namespace LateAgain.Audio;

/// <summary>
/// Manages background music, gameplay sound effects, danger-suspicion audio loop, and mute state
/// using OpenTK's built-in <see cref="OpenTK.Audio.OpenAL"/> with an automatic Windows WinMM fallback
/// when a native OpenAL runtime DLL is not installed on the host machine, and a safe silent no-op
/// fallback if audio hardware or WAV files are unavailable.
/// </summary>
public sealed class AudioManager : IDisposable
{
    public const string SoundBgmLoop = "bgm_loop";
    public const string SoundPaperThrow = "sfx_paper_throw";
    public const string SoundPaperHit = "sfx_paper_hit";
    public const string SoundTeacherAlert = "sfx_teacher_alert";
    public const string SoundSuspicionDanger = "sfx_suspicion_danger";
    public const string SoundWin = "sfx_win";
    public const string SoundLost = "sfx_lost";
    public const string SoundUiClick = "sfx_ui_click";
    public const string SoundPauseToggle = "sfx_pause_toggle";

    private const float BgmVolume = 0.45f;
    private const float DangerVolume = 0.65f;
    private const float SfxVolume = 0.80f;
    private const float UiVolume = 0.70f;
    private const float TeacherAlertMinCooldownSeconds = 0.08f;

    // Primary manifest filenames under Assets/Audio/, with graceful fallback aliases if user-supplied WAVs use short names.
    private static readonly (string Key, string[] CandidateFileNames)[] SoundManifest =
    {
        (SoundBgmLoop,         new[] { "bgm_loop.wav" }),
        (SoundPaperThrow,      new[] { "sfx_paper_throw.wav", "move.wav" }),
        (SoundPaperHit,        new[] { "sfx_paper_hit.wav", "click.wav" }),
        (SoundTeacherAlert,    new[] { "sfx_teacher_alert.wav", "select.wav" }),
        (SoundSuspicionDanger, new[] { "sfx_suspicion_danger.wav" }),
        (SoundWin,             new[] { "sfx_win.wav" }),
        (SoundLost,            new[] { "sfx_lost.wav", "loss.wav" }),
        (SoundUiClick,         new[] { "sfx_ui_click.wav", "start.wav", "click.wav" }),
        (SoundPauseToggle,     new[] { "sfx_pause_toggle.wav" })
    };

    private readonly IAudioBackend _backend;
    private readonly HashSet<string> _loadedSounds = new(StringComparer.Ordinal);

    private GameStateManager? _stateManager;
    private GameScene? _scene;

    private bool _isMuted;
    private bool _isDangerLoopPlaying;
    private float _teacherAlertCooldownRemaining;
    private int _lastAlertFrameTick = -1;
    private int _frameTickCounter;
    private bool _disposed;

    /// <summary>
    /// Gets whether audio output is currently muted via the <c>M</c> toggle.
    /// </summary>
    public bool IsMuted => _isMuted;

    /// <summary>
    /// Gets whether this manager has been disposed.
    /// </summary>
    public bool IsDisposed => _disposed;

    /// <summary>
    /// Gets the active audio backend name (<c>OpenAL</c>, <c>WinMM</c>, or <c>Silent</c>).
    /// </summary>
    public string ActiveBackendName => _backend.BackendName;

    public AudioManager()
    {
        _backend = CreateBackend();
        LoadAvailableAssets();
    }

    /// <summary>
    /// Subscribes audio triggers to <paramref name="stateManager"/> and <paramref name="scene"/> events.
    /// </summary>
    public void Attach(GameStateManager stateManager, GameScene scene)
    {
        if (_disposed)
        {
            return;
        }

        ArgumentNullException.ThrowIfNull(stateManager);
        ArgumentNullException.ThrowIfNull(scene);

        DetachEvents();

        _stateManager = stateManager;
        _scene = scene;

        _stateManager.StateChanged += OnGameStateChanged;
        _stateManager.RoundRestarted += OnRoundRestarted;
        _scene.PaperThrowController.ProjectileLaunched += OnPaperLaunched;
        _scene.PaperThrowController.DistractionCreated += OnPaperImpact;
        _scene.TeacherController.InvestigationAlerted += OnTeacherAlerted;
    }

    /// <summary>
    /// Toggles <see cref="IsMuted"/> without altering gameplay state.
    /// </summary>
    public bool ToggleMute()
    {
        SetMuted(!_isMuted);
        return _isMuted;
    }

    /// <summary>
    /// Sets <see cref="IsMuted"/>, immediately silencing active loops and suppressing new SFX when muted.
    /// </summary>
    public void SetMuted(bool muted)
    {
        if (_disposed || _isMuted == muted)
        {
            return;
        }

        _isMuted = muted;
        _backend.SetMuted(_isMuted);

        if (_isMuted)
        {
            if (_isDangerLoopPlaying)
            {
                _backend.StopLoop(SoundSuspicionDanger);
                _isDangerLoopPlaying = false;
            }

            _backend.StopAllOneShots();
            return;
        }

        // When unmuting during active gameplay, ensure BGM is audible if loaded.
        if (_stateManager is not null && _stateManager.CurrentState == GameState.Playing)
        {
            EnsureBgmPlaying();
        }
    }

    /// <summary>
    /// Updates frame cooldowns and synchronizes the high-suspicion danger loop (<c>&gt;= 70%</c> while playing).
    /// </summary>
    public void Update(float deltaTime, GameState currentState, float currentSuspicion)
    {
        if (_disposed)
        {
            return;
        }

        _frameTickCounter++;

        if (float.IsFinite(deltaTime) && deltaTime > 0f && _teacherAlertCooldownRemaining > 0f)
        {
            _teacherAlertCooldownRemaining = MathF.Max(0f, _teacherAlertCooldownRemaining - deltaTime);
        }

        bool shouldPlayDanger =
            !_isMuted &&
            currentState == GameState.Playing &&
            float.IsFinite(currentSuspicion) &&
            currentSuspicion >= GameUiOverlay.HighSuspicionThreshold &&
            _loadedSounds.Contains(SoundSuspicionDanger);

        if (shouldPlayDanger && !_isDangerLoopPlaying)
        {
            _backend.PlayLoop(SoundSuspicionDanger, DangerVolume, restartfromZero: true);
            _isDangerLoopPlaying = true;
        }
        else if (!shouldPlayDanger && _isDangerLoopPlaying)
        {
            _backend.StopLoop(SoundSuspicionDanger);
            _isDangerLoopPlaying = false;
        }
    }

    public void PlayUiClick() => PlayOneShotIfAllowed(SoundUiClick, UiVolume);

    public void PlayPauseToggle() => PlayOneShotIfAllowed(SoundPauseToggle, UiVolume);

    private void OnPaperLaunched() => PlayOneShotIfAllowed(SoundPaperThrow, SfxVolume);

    private void OnPaperImpact(DistractionEvent _) => PlayOneShotIfAllowed(SoundPaperHit, SfxVolume);

    private void OnTeacherAlerted(DistractionEvent _)
    {
        if (_disposed || _isMuted)
        {
            return;
        }

        // Guard against multiple distraction triggers on the exact same frame or sub-step tick.
        if (_lastAlertFrameTick == _frameTickCounter || _teacherAlertCooldownRemaining > 0f)
        {
            return;
        }

        _lastAlertFrameTick = _frameTickCounter;
        _teacherAlertCooldownRemaining = TeacherAlertMinCooldownSeconds;
        PlayOneShotIfAllowed(SoundTeacherAlert, SfxVolume);
    }

    private void OnGameStateChanged(GameState previousState, GameState newState)
    {
        if (_disposed)
        {
            return;
        }

        switch (newState)
        {
            case GameState.Playing:
                if (previousState == GameState.Paused)
                {
                    if (_loadedSounds.Contains(SoundBgmLoop))
                    {
                        _backend.ResumeLoop(SoundBgmLoop, BgmVolume);
                    }
                }
                else
                {
                    ResetAndStartBgm();
                }
                break;

            case GameState.Paused:
                StopDangerLoop();
                if (_loadedSounds.Contains(SoundBgmLoop))
                {
                    _backend.PauseLoop(SoundBgmLoop);
                }
                break;

            case GameState.MainMenu:
                StopDangerLoop();
                StopAndResetBgm();
                _backend.StopAllOneShots();
                break;

            case GameState.Won:
                StopDangerLoop();
                StopAndResetBgm();
                PlayOneShotIfAllowed(SoundWin, SfxVolume);
                break;

            case GameState.Lost:
                StopDangerLoop();
                StopAndResetBgm();
                PlayOneShotIfAllowed(SoundLost, SfxVolume);
                break;
        }
    }

    private void OnRoundRestarted()
    {
        if (_disposed)
        {
            return;
        }

        _teacherAlertCooldownRemaining = 0f;
        StopDangerLoop();
        _backend.StopAllOneShots();
        StopAndResetBgm();

        if (_stateManager is null || _stateManager.CurrentState == GameState.Playing)
        {
            ResetAndStartBgm();
        }
    }

    private void EnsureBgmPlaying()
    {
        if (_loadedSounds.Contains(SoundBgmLoop))
        {
            _backend.PlayLoop(SoundBgmLoop, BgmVolume, restartfromZero: false);
        }
    }

    private void ResetAndStartBgm()
    {
        if (_loadedSounds.Contains(SoundBgmLoop))
        {
            _backend.PlayLoop(SoundBgmLoop, BgmVolume, restartfromZero: true);
        }
    }

    private void StopAndResetBgm()
    {
        if (_loadedSounds.Contains(SoundBgmLoop))
        {
            _backend.StopLoop(SoundBgmLoop);
        }
    }

    private void StopDangerLoop()
    {
        if (_isDangerLoopPlaying || _loadedSounds.Contains(SoundSuspicionDanger))
        {
            _backend.StopLoop(SoundSuspicionDanger);
            _isDangerLoopPlaying = false;
        }
    }

    private void PlayOneShotIfAllowed(string key, float volume)
    {
        if (_disposed || _isMuted || !_loadedSounds.Contains(key))
        {
            return;
        }

        _backend.PlayOneShot(key, volume);
    }

    private void LoadAvailableAssets()
    {
        if (_backend is NullAudioBackend)
        {
            return;
        }

        string? audioDir = ResolveAudioDirectory();
        if (audioDir is null)
        {
            Console.WriteLine("[Audio] Assets/Audio directory not found; running silently.");
            return;
        }

        foreach ((string key, string[] candidates) in SoundManifest)
        {
            string? resolvedFile = ResolveCandidateFile(audioDir, candidates);
            if (resolvedFile is null)
            {
                continue;
            }

            if (WavDecoder.TryDecodeToPcm16(resolvedFile, out WavPcmData wavData) &&
                _backend.TryLoadSound(key, wavData))
            {
                _loadedSounds.Add(key);
            }
            else
            {
                Console.WriteLine($"[Audio] Could not load WAV '{Path.GetFileName(resolvedFile)}' for '{key}'; skipping.");
            }
        }

        Console.WriteLine($"[Audio] Backend '{_backend.BackendName}' active ({_loadedSounds.Count}/{SoundManifest.Length} cues ready).");
    }

    private static string? ResolveAudioDirectory()
    {
        string baseDir = AppContext.BaseDirectory;

        // Check AppContext.BaseDirectory first (standard published / bin output), then fallback to project root if needed.
        string[] roots =
        {
            baseDir,
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", ".."))
        };

        foreach (string root in roots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            string? assetsDir = FindSubdirectoryIgnoreCase(root, "Assets");
            if (assetsDir is null)
            {
                continue;
            }

            string? audioDir = FindSubdirectoryIgnoreCase(assetsDir, "Audio");
            if (audioDir is not null)
            {
                return audioDir;
            }
        }

        return null;
    }

    private static string? FindSubdirectoryIgnoreCase(string parentDir, string targetName)
    {
        string direct = Path.Combine(parentDir, targetName);
        if (Directory.Exists(direct))
        {
            return direct;
        }

        try
        {
            foreach (string dir in Directory.EnumerateDirectories(parentDir))
            {
                if (string.Equals(Path.GetFileName(dir), targetName, StringComparison.OrdinalIgnoreCase))
                {
                    return dir;
                }
            }
        }
        catch (Exception)
        {
            // Ignore permission or IO errors during directory probe.
        }

        return null;
    }

    private static string? ResolveCandidateFile(string audioDir, string[] candidates)
    {
        foreach (string candidate in candidates)
        {
            string direct = Path.Combine(audioDir, candidate);
            if (File.Exists(direct))
            {
                return direct;
            }

            try
            {
                foreach (string file in Directory.EnumerateFiles(audioDir))
                {
                    if (string.Equals(Path.GetFileName(file), candidate, StringComparison.OrdinalIgnoreCase))
                    {
                        return file;
                    }
                }
            }
            catch (Exception)
            {
                // Ignore IO enumeration errors and continue.
            }
        }

        return null;
    }

    private static IAudioBackend CreateBackend()
    {
        if (OpenAlAudioBackend.TryCreate(out IAudioBackend? openAl) && openAl is not null)
        {
            return openAl;
        }

        if (OperatingSystem.IsWindows() &&
            WinMmAudioBackend.TryCreate(out IAudioBackend? winMm) && winMm is not null)
        {
            return winMm;
        }

        Console.WriteLine("[Audio] No supported audio backend available; running silently.");
        return new NullAudioBackend();
    }

    private void DetachEvents()
    {
        if (_stateManager is not null)
        {
            _stateManager.StateChanged -= OnGameStateChanged;
            _stateManager.RoundRestarted -= OnRoundRestarted;
            _stateManager = null;
        }

        if (_scene is not null)
        {
            _scene.PaperThrowController.ProjectileLaunched -= OnPaperLaunched;
            _scene.PaperThrowController.DistractionCreated -= OnPaperImpact;
            _scene.TeacherController.InvestigationAlerted -= OnTeacherAlerted;
            _scene = null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DetachEvents();
        _isDangerLoopPlaying = false;
        _loadedSounds.Clear();

        try
        {
            _backend.Dispose();
        }
        catch (Exception)
        {
            // Never throw during shutdown audio teardown.
        }
    }

    private readonly record struct WavPcmData(byte[] Pcm16Bytes, int Channels, int SampleRate);

    private static class WavDecoder
    {
        private const ushort WaveFormatPcm = 1;
        private const ushort WaveFormatIeeeFloat = 3;
        private const ushort WaveFormatExtensible = 0xFFFE;
        private const int MaxCompatibleSampleRate = 48000;

        public static bool TryDecodeToPcm16(string filePath, out WavPcmData result)
        {
            result = default;

            try
            {
                byte[] bytes = File.ReadAllBytes(filePath);
                if (bytes.Length < 44)
                {
                    return false;
                }

                if (Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" ||
                    Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
                {
                    return false;
                }

                ushort formatTag = 0;
                int channels = 0;
                int sampleRate = 0;
                int bitsPerSample = 0;
                int dataOffset = -1;
                int dataLength = 0;

                int pos = 12;
                while (pos + 8 <= bytes.Length)
                {
                    string chunkId = Encoding.ASCII.GetString(bytes, pos, 4);
                    int chunkSize = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(pos + 4, 4));
                    if (chunkSize < 0)
                    {
                        break;
                    }

                    int payloadStart = pos + 8;
                    int available = bytes.Length - payloadStart;
                    int safePayloadSize = Math.Min(chunkSize, available);

                    if (chunkId == "fmt " && safePayloadSize >= 16)
                    {
                        formatTag = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(payloadStart, 2));
                        channels = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(payloadStart + 2, 2));
                        sampleRate = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(payloadStart + 4, 4));
                        bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(payloadStart + 14, 2));

                        if (formatTag == WaveFormatExtensible && safePayloadSize >= 26)
                        {
                            formatTag = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(payloadStart + 24, 2));
                        }
                    }
                    else if (chunkId == "data" && safePayloadSize > 0)
                    {
                        dataOffset = payloadStart;
                        dataLength = safePayloadSize;
                    }

                    long nextPos = (long)payloadStart + chunkSize + (chunkSize & 1);
                    if (nextPos <= pos || nextPos > bytes.Length)
                    {
                        break;
                    }

                    pos = (int)nextPos;
                }

                if ((channels is not (1 or 2)) || sampleRate <= 0 || dataOffset < 0 || dataLength <= 0)
                {
                    return false;
                }

                ReadOnlySpan<byte> rawSpan = bytes.AsSpan(dataOffset, dataLength);
                short[]? samples = ConvertToInt16Samples(rawSpan, formatTag, bitsPerSample);
                if (samples is null || samples.Length < channels)
                {
                    return false;
                }

                // Downsample ultra-high rates (e.g., 192 kHz) to <= 48 kHz for broad OpenAL/driver compatibility.
                while (sampleRate > MaxCompatibleSampleRate && (sampleRate % 2 == 0) && (samples.Length >= channels * 4))
                {
                    samples = DownsampleByTwo(samples, channels);
                    sampleRate /= 2;
                }

                byte[] pcm16Bytes = new byte[samples.Length * sizeof(short)];
                for (int i = 0; i < samples.Length; i++)
                {
                    BinaryPrimitives.WriteInt16LittleEndian(pcm16Bytes.AsSpan(i * 2, 2), samples[i]);
                }

                result = new WavPcmData(pcm16Bytes, channels, sampleRate);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static short[]? ConvertToInt16Samples(ReadOnlySpan<byte> data, ushort formatTag, int bitsPerSample)
        {
            if (formatTag == WaveFormatPcm)
            {
                switch (bitsPerSample)
                {
                    case 8:
                    {
                        short[] output = new short[data.Length];
                        for (int i = 0; i < data.Length; i++)
                        {
                            output[i] = (short)((data[i] - 128) << 8);
                        }
                        return output;
                    }

                    case 16:
                    {
                        int count = data.Length / 2;
                        short[] output = new short[count];
                        for (int i = 0; i < count; i++)
                        {
                            output[i] = BinaryPrimitives.ReadInt16LittleEndian(data.Slice(i * 2, 2));
                        }
                        return output;
                    }

                    case 24:
                    {
                        int count = data.Length / 3;
                        short[] output = new short[count];
                        for (int i = 0; i < count; i++)
                        {
                            int b1 = data[(i * 3) + 1];
                            int b2 = (sbyte)data[(i * 3) + 2];
                            output[i] = (short)((b2 << 8) | b1);
                        }
                        return output;
                    }

                    case 32:
                    {
                        int count = data.Length / 4;
                        short[] output = new short[count];
                        for (int i = 0; i < count; i++)
                        {
                            int sample32 = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(i * 4, 4));
                            output[i] = (short)(sample32 >> 16);
                        }
                        return output;
                    }
                }
            }
            else if (formatTag == WaveFormatIeeeFloat && bitsPerSample == 32)
            {
                int count = data.Length / 4;
                short[] output = new short[count];
                for (int i = 0; i < count; i++)
                {
                    float sample = BinaryPrimitives.ReadSingleLittleEndian(data.Slice(i * 4, 4));
                    float clamped = float.IsFinite(sample) ? Math.Clamp(sample, -1f, 1f) : 0f;
                    output[i] = (short)MathF.Round(clamped * short.MaxValue);
                }
                return output;
            }

            return null;
        }

        private static short[] DownsampleByTwo(short[] input, int channels)
        {
            int inputFrames = input.Length / channels;
            int outputFrames = inputFrames / 2;
            short[] output = new short[outputFrames * channels];

            for (int frame = 0; frame < outputFrames; frame++)
            {
                int src0 = (frame * 2) * channels;
                int src1 = src0 + channels;
                int dst = frame * channels;

                for (int ch = 0; ch < channels; ch++)
                {
                    output[dst + ch] = (short)((input[src0 + ch] + input[src1 + ch]) / 2);
                }
            }

            return output;
        }
    }

    private interface IAudioBackend : IDisposable
    {
        string BackendName { get; }
        bool TryLoadSound(string key, WavPcmData wav);
        void PlayLoop(string key, float volume, bool restartfromZero);
        void PauseLoop(string key);
        void ResumeLoop(string key, float volume);
        void StopLoop(string key);
        void PlayOneShot(string key, float volume);
        void StopAllOneShots();
        void SetMuted(bool muted);
    }

    private sealed class NullAudioBackend : IAudioBackend
    {
        public string BackendName => "Silent";
        public bool TryLoadSound(string key, WavPcmData wav) => false;
        public void PlayLoop(string key, float volume, bool restartfromZero) { }
        public void PauseLoop(string key) { }
        public void ResumeLoop(string key, float volume) { }
        public void StopLoop(string key) { }
        public void PlayOneShot(string key, float volume) { }
        public void StopAllOneShots() { }
        public void SetMuted(bool muted) { }
        public void Dispose() { }
    }

    /// <summary>
    /// Primary OpenTK OpenAL audio backend.
    /// </summary>
    private sealed class OpenAlAudioBackend : IAudioBackend
    {
        private const int OneShotPoolSize = 8;

        private ALDevice _device;
        private ALContext _context;
        private readonly Dictionary<string, int> _buffers = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _loopSources = new(StringComparer.Ordinal);
        private readonly int[] _oneShotSources = new int[OneShotPoolSize];
        private int _nextOneShotIndex;
        private bool _muted;
        private bool _disposed;

        public string BackendName => "OpenAL";

        private OpenAlAudioBackend(ALDevice device, ALContext context)
        {
            _device = device;
            _context = context;

            for (int i = 0; i < OneShotPoolSize; i++)
            {
                _oneShotSources[i] = AL.GenSource();
            }
        }

        public static bool TryCreate(out IAudioBackend? backend)
        {
            backend = null;
            ALDevice device = ALDevice.Null;
            ALContext context = ALContext.Null;

            try
            {
                device = ALC.OpenDevice(null);
                if (device == ALDevice.Null)
                {
                    return false;
                }

                context = ALC.CreateContext(device, (int[]?)null);
                if (context == ALContext.Null || !ALC.MakeContextCurrent(context))
                {
                    if (context != ALContext.Null)
                    {
                        ALC.DestroyContext(context);
                    }
                    ALC.CloseDevice(device);
                    return false;
                }

                // Clear initial OpenAL error state.
                _ = AL.GetError();

                backend = new OpenAlAudioBackend(device, context);
                return true;
            }
            catch (Exception)
            {
                try
                {
                    if (context != ALContext.Null)
                    {
                        ALC.MakeContextCurrent(ALContext.Null);
                        ALC.DestroyContext(context);
                    }
                    if (device != ALDevice.Null)
                    {
                        ALC.CloseDevice(device);
                    }
                }
                catch (Exception)
                {
                    // Ignore cleanup error during failed probe.
                }

                return false;
            }
        }

        public bool TryLoadSound(string key, WavPcmData wav)
        {
            if (_disposed)
            {
                return false;
            }

            try
            {
                ALFormat format = wav.Channels == 2 ? ALFormat.Stereo16 : ALFormat.Mono16;
                int buffer = AL.GenBuffer();
                AL.BufferData(buffer, format, wav.Pcm16Bytes, wav.SampleRate);

                if (AL.GetError() != ALError.NoError)
                {
                    if (buffer != 0)
                    {
                        AL.DeleteBuffer(buffer);
                    }
                    return false;
                }

                _buffers[key] = buffer;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public void PlayLoop(string key, float volume, bool restartfromZero)
        {
            if (_disposed || !_buffers.TryGetValue(key, out int buffer))
            {
                return;
            }

            int source = GetOrCreateLoopSource(key, buffer);
            AL.Source(source, ALSourceb.Looping, true);
            AL.Source(source, ALSourcef.Gain, _muted ? 0f : Math.Clamp(volume, 0f, 1f));

            AL.GetSource(source, ALGetSourcei.SourceState, out int stateValue);
            ALSourceState state = (ALSourceState)stateValue;

            if (restartfromZero)
            {
                AL.SourceStop(source);
                AL.SourceRewind(source);
                AL.SourcePlay(source);
            }
            else if (state != ALSourceState.Playing)
            {
                AL.SourcePlay(source);
            }
        }

        public void PauseLoop(string key)
        {
            if (_disposed || !_loopSources.TryGetValue(key, out int source))
            {
                return;
            }

            AL.GetSource(source, ALGetSourcei.SourceState, out int stateValue);
            if ((ALSourceState)stateValue == ALSourceState.Playing)
            {
                AL.SourcePause(source);
            }
        }

        public void ResumeLoop(string key, float volume)
        {
            if (_disposed || !_buffers.TryGetValue(key, out int buffer))
            {
                return;
            }

            int source = GetOrCreateLoopSource(key, buffer);
            AL.Source(source, ALSourceb.Looping, true);
            AL.Source(source, ALSourcef.Gain, _muted ? 0f : Math.Clamp(volume, 0f, 1f));
            AL.SourcePlay(source);
        }

        public void StopLoop(string key)
        {
            if (_disposed || !_loopSources.TryGetValue(key, out int source))
            {
                return;
            }

            AL.SourceStop(source);
            AL.SourceRewind(source);
        }

        public void PlayOneShot(string key, float volume)
        {
            if (_disposed || _muted || !_buffers.TryGetValue(key, out int buffer))
            {
                return;
            }

            int source = SelectOneShotSource();
            AL.SourceStop(source);
            AL.Source(source, ALSourceb.Looping, false);
            AL.Source(source, ALSourcei.Buffer, buffer);
            AL.Source(source, ALSourcef.Gain, Math.Clamp(volume, 0f, 1f));
            AL.SourcePlay(source);
        }

        public void StopAllOneShots()
        {
            if (_disposed)
            {
                return;
            }

            for (int i = 0; i < _oneShotSources.Length; i++)
            {
                int src = _oneShotSources[i];
                if (src != 0)
                {
                    AL.SourceStop(src);
                    AL.Source(src, ALSourcei.Buffer, 0);
                }
            }
        }

        public void SetMuted(bool muted)
        {
            if (_disposed)
            {
                return;
            }

            _muted = muted;
            AL.Listener(ALListenerf.Gain, _muted ? 0f : 1f);
        }

        private int GetOrCreateLoopSource(string key, int buffer)
        {
            if (_loopSources.TryGetValue(key, out int existing))
            {
                return existing;
            }

            int source = AL.GenSource();
            AL.Source(source, ALSourcei.Buffer, buffer);
            AL.Source(source, ALSourceb.Looping, true);
            _loopSources[key] = source;
            return source;
        }

        private int SelectOneShotSource()
        {
            for (int i = 0; i < _oneShotSources.Length; i++)
            {
                int candidate = _oneShotSources[i];
                AL.GetSource(candidate, ALGetSourcei.SourceState, out int state);
                if ((ALSourceState)state != ALSourceState.Playing)
                {
                    return candidate;
                }
            }

            int fallback = _oneShotSources[_nextOneShotIndex];
            _nextOneShotIndex = (_nextOneShotIndex + 1) % _oneShotSources.Length;
            return fallback;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            foreach (int src in _loopSources.Values)
            {
                if (src != 0)
                {
                    AL.SourceStop(src);
                    AL.Source(src, ALSourcei.Buffer, 0);
                    AL.DeleteSource(src);
                }
            }
            _loopSources.Clear();

            for (int i = 0; i < _oneShotSources.Length; i++)
            {
                int src = _oneShotSources[i];
                if (src != 0)
                {
                    AL.SourceStop(src);
                    AL.Source(src, ALSourcei.Buffer, 0);
                    AL.DeleteSource(src);
                    _oneShotSources[i] = 0;
                }
            }

            foreach (int buf in _buffers.Values)
            {
                if (buf != 0)
                {
                    AL.DeleteBuffer(buf);
                }
            }
            _buffers.Clear();

            if (_context != ALContext.Null)
            {
                ALC.MakeContextCurrent(ALContext.Null);
                ALC.DestroyContext(_context);
                _context = ALContext.Null;
            }

            if (_device != ALDevice.Null)
            {
                ALC.CloseDevice(_device);
                _device = ALDevice.Null;
            }
        }
    }

    /// <summary>
    /// Built-in Windows WinMM (<c>winmm.dll</c>) multi-voice fallback when native <c>openal32.dll</c> is absent.
    /// </summary>
    private sealed class WinMmAudioBackend : IAudioBackend
    {
        private const int WaveMapper = -1;
        private const ushort WaveFormatPcm = 1;
        private const uint WhdrDone = 0x00000001u;
        private const uint WhdrBeginLoop = 0x00000004u;
        private const uint WhdrEndLoop = 0x00000008u;
        private const int MaxActiveOneShots = 6;

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveFormatEx
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHeader
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        [DllImport("winmm.dll")]
        private static extern int waveOutGetNumDevs();

        [DllImport("winmm.dll")]
        private static extern int waveOutOpen(
            out IntPtr hWaveOut,
            int uDeviceID,
            ref WaveFormatEx lpFormat,
            IntPtr dwCallback,
            IntPtr dwInstance,
            uint dwFlags);

        [DllImport("winmm.dll")]
        private static extern int waveOutPrepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutUnprepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutWrite(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutPause(IntPtr hWaveOut);

        [DllImport("winmm.dll")]
        private static extern int waveOutRestart(IntPtr hWaveOut);

        [DllImport("winmm.dll")]
        private static extern int waveOutReset(IntPtr hWaveOut);

        [DllImport("winmm.dll")]
        private static extern int waveOutClose(IntPtr hWaveOut);

        [DllImport("winmm.dll")]
        private static extern int waveOutSetVolume(IntPtr hWaveOut, uint dwVolume);

        private sealed class PinnedClip : IDisposable
        {
            public WavPcmData Data { get; }
            public GCHandle Pin { get; private set; }
            private bool _disposed;

            public PinnedClip(WavPcmData data)
            {
                Data = data;
                Pin = GCHandle.Alloc(data.Pcm16Bytes, GCHandleType.Pinned);
            }

            public IntPtr DataPtr => Pin.AddrOfPinnedObject();
            public uint ByteLength => (uint)Data.Pcm16Bytes.Length;

            public WaveFormatEx CreateFormat()
            {
                ushort blockAlign = (ushort)(Data.Channels * 2);
                return new WaveFormatEx
                {
                    wFormatTag = WaveFormatPcm,
                    nChannels = (ushort)Data.Channels,
                    nSamplesPerSec = (uint)Data.SampleRate,
                    wBitsPerSample = 16,
                    nBlockAlign = blockAlign,
                    nAvgBytesPerSec = (uint)(Data.SampleRate * blockAlign),
                    cbSize = 0
                };
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                if (Pin.IsAllocated)
                {
                    Pin.Free();
                }
            }
        }

        private sealed class WaveVoice : IDisposable
        {
            private static readonly int HeaderSize = Marshal.SizeOf<WaveHeader>();

            private IntPtr _hWaveOut;
            private IntPtr _pHeader;
            private bool _prepared;
            private bool _isPlaying;
            private bool _isPaused;
            private float _configuredVolume = 1f;
            private bool _disposed;

            public bool IsPlaying => _isPlaying;
            public bool IsPaused => _isPaused;

            private WaveVoice(IntPtr hWaveOut)
            {
                _hWaveOut = hWaveOut;
                _pHeader = Marshal.AllocHGlobal(HeaderSize);
            }

            public static WaveVoice? TryCreate(PinnedClip clip)
            {
                WaveFormatEx fmt = clip.CreateFormat();
                if (waveOutOpen(out IntPtr handle, WaveMapper, ref fmt, IntPtr.Zero, IntPtr.Zero, 0) != 0 ||
                    handle == IntPtr.Zero)
                {
                    return null;
                }

                return new WaveVoice(handle);
            }

            public void Start(PinnedClip clip, bool loop, float volume, bool muted)
            {
                if (_disposed || _hWaveOut == IntPtr.Zero)
                {
                    return;
                }

                StopAndReset();

                _configuredVolume = Math.Clamp(volume, 0f, 1f);
                ApplyVolume(muted);

                var header = new WaveHeader
                {
                    lpData = clip.DataPtr,
                    dwBufferLength = clip.ByteLength,
                    dwFlags = loop ? (WhdrBeginLoop | WhdrEndLoop) : 0u,
                    dwLoops = loop ? uint.MaxValue : 0u
                };

                Marshal.StructureToPtr(header, _pHeader, fDeleteOld: false);

                if (waveOutPrepareHeader(_hWaveOut, _pHeader, HeaderSize) != 0)
                {
                    return;
                }

                _prepared = true;

                if (waveOutWrite(_hWaveOut, _pHeader, HeaderSize) == 0)
                {
                    _isPlaying = true;
                    _isPaused = false;
                }
                else
                {
                    _ = waveOutUnprepareHeader(_hWaveOut, _pHeader, HeaderSize);
                    _prepared = false;
                }
            }

            public void Pause()
            {
                if (!_disposed && _hWaveOut != IntPtr.Zero && _isPlaying && !_isPaused)
                {
                    _ = waveOutPause(_hWaveOut);
                    _isPaused = true;
                }
            }

            public void Resume(float volume, bool muted)
            {
                if (_disposed || _hWaveOut == IntPtr.Zero)
                {
                    return;
                }

                _configuredVolume = Math.Clamp(volume, 0f, 1f);
                ApplyVolume(muted);

                if (_isPlaying && _isPaused)
                {
                    _ = waveOutRestart(_hWaveOut);
                    _isPaused = false;
                }
            }

            public void StopAndReset()
            {
                if (_disposed || _hWaveOut == IntPtr.Zero)
                {
                    return;
                }

                if (_isPlaying || _prepared)
                {
                    _ = waveOutReset(_hWaveOut);
                }

                if (_prepared)
                {
                    _ = waveOutUnprepareHeader(_hWaveOut, _pHeader, HeaderSize);
                    _prepared = false;
                }

                _isPlaying = false;
                _isPaused = false;
            }

            public bool HasFinishedOneShot()
            {
                if (_disposed || !_prepared || _pHeader == IntPtr.Zero)
                {
                    return true;
                }

                WaveHeader current = Marshal.PtrToStructure<WaveHeader>(_pHeader);
                return (current.dwFlags & WhdrDone) != 0;
            }

            public void ApplyVolume(bool muted)
            {
                if (_disposed || _hWaveOut == IntPtr.Zero)
                {
                    return;
                }

                ushort channelVol = muted
                    ? (ushort)0
                    : (ushort)MathF.Round(Math.Clamp(_configuredVolume, 0f, 1f) * ushort.MaxValue);
                uint packed = (uint)channelVol | ((uint)channelVol << 16);
                _ = waveOutSetVolume(_hWaveOut, packed);
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                StopAndReset();
                _disposed = true;

                if (_hWaveOut != IntPtr.Zero)
                {
                    _ = waveOutClose(_hWaveOut);
                    _hWaveOut = IntPtr.Zero;
                }

                if (_pHeader != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(_pHeader);
                    _pHeader = IntPtr.Zero;
                }
            }
        }

        private readonly Dictionary<string, PinnedClip> _clips = new(StringComparer.Ordinal);
        private readonly Dictionary<string, WaveVoice> _loopVoices = new(StringComparer.Ordinal);
        private readonly List<WaveVoice> _activeOneShots = new(MaxActiveOneShots);
        private bool _muted;
        private bool _disposed;

        public string BackendName => "WinMM";

        public static bool TryCreate(out IAudioBackend? backend)
        {
            backend = null;
            try
            {
                if (waveOutGetNumDevs() <= 0)
                {
                    return false;
                }

                backend = new WinMmAudioBackend();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool TryLoadSound(string key, WavPcmData wav)
        {
            if (_disposed)
            {
                return false;
            }

            try
            {
                _clips[key] = new PinnedClip(wav);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public void PlayLoop(string key, float volume, bool restartfromZero)
        {
            if (_disposed || !_clips.TryGetValue(key, out PinnedClip? clip))
            {
                return;
            }

            if (!_loopVoices.TryGetValue(key, out WaveVoice? voice))
            {
                voice = WaveVoice.TryCreate(clip);
                if (voice is null)
                {
                    return;
                }

                _loopVoices[key] = voice;
            }

            if (restartfromZero || !voice.IsPlaying)
            {
                voice.Start(clip, loop: true, volume, _muted);
            }
            else if (voice.IsPaused)
            {
                voice.Resume(volume, _muted);
            }
            else
            {
                voice.ApplyVolume(_muted);
            }
        }

        public void PauseLoop(string key)
        {
            if (!_disposed && _loopVoices.TryGetValue(key, out WaveVoice? voice))
            {
                voice.Pause();
            }
        }

        public void ResumeLoop(string key, float volume)
        {
            if (_disposed || !_clips.TryGetValue(key, out PinnedClip? clip))
            {
                return;
            }

            if (_loopVoices.TryGetValue(key, out WaveVoice? voice))
            {
                if (voice.IsPaused)
                {
                    voice.Resume(volume, _muted);
                }
                else if (!voice.IsPlaying)
                {
                    voice.Start(clip, loop: true, volume, _muted);
                }
            }
            else
            {
                PlayLoop(key, volume, restartfromZero: false);
            }
        }

        public void StopLoop(string key)
        {
            if (!_disposed && _loopVoices.TryGetValue(key, out WaveVoice? voice))
            {
                voice.StopAndReset();
            }
        }

        public void PlayOneShot(string key, float volume)
        {
            if (_disposed || _muted || !_clips.TryGetValue(key, out PinnedClip? clip))
            {
                return;
            }

            ReclaimFinishedOneShots();

            if (_activeOneShots.Count >= MaxActiveOneShots)
            {
                WaveVoice oldest = _activeOneShots[0];
                _activeOneShots.RemoveAt(0);
                oldest.Dispose();
            }

            WaveVoice? voice = WaveVoice.TryCreate(clip);
            if (voice is null)
            {
                return;
            }

            voice.Start(clip, loop: false, volume, _muted);
            _activeOneShots.Add(voice);
        }

        public void StopAllOneShots()
        {
            for (int i = _activeOneShots.Count - 1; i >= 0; i--)
            {
                _activeOneShots[i].Dispose();
            }
            _activeOneShots.Clear();
        }

        public void SetMuted(bool muted)
        {
            if (_disposed)
            {
                return;
            }

            _muted = muted;
            foreach (WaveVoice voice in _loopVoices.Values)
            {
                voice.ApplyVolume(_muted);
            }

            if (_muted)
            {
                StopAllOneShots();
            }
        }

        private void ReclaimFinishedOneShots()
        {
            for (int i = _activeOneShots.Count - 1; i >= 0; i--)
            {
                if (_activeOneShots[i].HasFinishedOneShot())
                {
                    _activeOneShots[i].Dispose();
                    _activeOneShots.RemoveAt(i);
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            StopAllOneShots();

            foreach (WaveVoice voice in _loopVoices.Values)
            {
                voice.Dispose();
            }
            _loopVoices.Clear();

            foreach (PinnedClip clip in _clips.Values)
            {
                clip.Dispose();
            }
            _clips.Clear();
        }
    }
}
