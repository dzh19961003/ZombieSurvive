using Godot;
using System;

internal enum RadioChannel { Broadcast, Music, Off }

public partial class Radio : Area2D
{
    private const string RadioExclusiveTrack = "res://Assets/sound/radio_bgm.mp3";

    private static readonly string[] MusicTracks =
    {
        RadioExclusiveTrack,
        "res://Assets/sound/daybreak.mp3",
    };

    private AudioStreamPlayer _music;
    private AudioStreamPlayer _change;
    private bool _musicAllowed;
    private RadioReminder _reminder;

    internal bool IsTuning => _change.Playing;
    internal event Action TuningFinished;
    internal event Action MusicSelectedManually;

    public override void _Ready()
    {
        InputEvent += OnMousePressed;
        _music = new AudioStreamPlayer { Name = "RadioMusic", Bus = "Music" };
        AddChild(_music);
        _change = AddPlayer("RadioChange", "Effects", "radio_change", loop: false);
        _change.Finished += OnTuningFinished;
        _reminder = new RadioReminder { Name = "MorningReminder" };
        AddChild(_reminder);
    }

    public override void _ExitTree()
    {
        _change.Finished -= OnTuningFinished;
        _change.Stop();
        _change.Stream = null;
        _music.Stop();
        _music.Stream = null;
    }

    private AudioStreamPlayer AddPlayer(string playerName, string bus, string file, bool loop)
    {
        var clip = GD.Load<AudioStreamMP3>($"res://Assets/sound/{file}.mp3");
        if (clip != null) clip.Loop = loop;
        var player = new AudioStreamPlayer { Name = playerName, Bus = bus, Stream = clip };
        AddChild(player);
        return player;
    }

    private void OnMousePressed(Node viewport, InputEvent @event, long shapeIdx)
    {
        if (@event is InputEventMouseButton mouseButton && mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.Left)
        {
            OpenRadioUI();
        }
    }

    internal void OpenRadioUI()
    {
        if (UIManager.Instance is { } ui && !ui.IsSceneClickBlocked())
        {
            if (ui.ShowUI(Paths.RadioUI) is RadioUI panel)
                panel.Open(this);
        }
    }

    internal void PrepareForOpen()
    {
        var game = GameManager.Instance;
        if (game == null || game.RadioLastOpenedDay == game.DayCount) return;
        game.RadioLastOpenedDay = game.DayCount;
        _reminder.ResetReminder();
        SelectChannel(RadioChannel.Broadcast, withTuningSound: false);
    }

    internal void SelectChannel(RadioChannel channel, bool withTuningSound)
    {
        var game = GameManager.Instance;
        if (game == null) return;
        RadioChannel previous = game.SelectedRadioChannel;
        if (previous == channel && withTuningSound)
        {
            if (channel == RadioChannel.Music) MusicSelectedManually?.Invoke();
            return;
        }

        _change.Stop();
        game.SelectedRadioChannel = channel;
        if (withTuningSound && previous != channel && previous != RadioChannel.Off && channel != RadioChannel.Off)
            _change.Play();
        if (withTuningSound && channel == RadioChannel.Music)
            MusicSelectedManually?.Invoke();
        RefreshMusic();
    }

    internal void SetMusicAllowed(bool allowed)
    {
        _musicAllowed = allowed;
        RefreshMusic();
    }

    private void OnTuningFinished()
    {
        RefreshMusic();
        TuningFinished?.Invoke();
    }

    private void RefreshMusic()
    {
        if (!_musicAllowed || IsTuning
            || GameManager.Instance is not { SelectedRadioChannel: RadioChannel.Music } game)
        {
            if (_music.Playing) _music.Stop();
            return;
        }

        string track = GetTrackForDay(game.RadioPlaylistSeed, game.DayCount);
        if (_music.Stream?.ResourcePath != track)
        {
            _music.Stop();
            _music.VolumeLinear = track == RadioExclusiveTrack ? 0.7f : 1f;
            var clip = GD.Load<AudioStreamMP3>(track);
            if (clip != null) clip.Loop = true;
            _music.Stream = clip;
        }
        if (!_music.Playing && _music.Stream != null) _music.Play();
    }

    private static string GetTrackForDay(int seed, int day)
    {
        // 同一个存档的歌单固定，整轮播完再从头开始。
        var tracks = (string[])MusicTracks.Clone();
        new Random(seed).Shuffle(tracks.AsSpan());
        return tracks[(Math.Max(1, day) - 1) % tracks.Length];
    }
}
