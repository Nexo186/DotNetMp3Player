using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace DotNetMp3Player;

public class Track
{
    public string FilePath { get; set; } = "";
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string FileName => Path.GetFileName(FilePath);
}

public partial class MainWindow : Window
{
    private readonly MediaPlayer _player = new();
    private readonly ObservableCollection<Track> _playlist = new();
    private readonly DispatcherTimer _timer = new();
    private readonly Random _rng = new();
    private bool _isDraggingSeek = false;
    private bool _isPlaying = false;
    private int _currentIndex = -1;

    private static readonly string[] SupportedExts = [".mp3", ".wav", ".wma", ".m4a", ".aac", ".flac", ".ogg", ".webm"];

    public MainWindow()
    {
        InitializeComponent();
        PlaylistBox.ItemsSource = _playlist;

        _player.Volume = VolumeSlider.Value;
        _player.MediaOpened += Player_MediaOpened;
        _player.MediaEnded += Player_MediaEnded;
        _player.MediaFailed += Player_MediaFailed;

        _timer.Interval = TimeSpan.FromMilliseconds(250);
        _timer.Tick += Timer_Tick;
        _timer.Start();

        UpdateStats();
    }

    // ---------- Playlist management ----------
    private void AddFiles_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Select MP3 files",
            Filter = "Audio Files|*.mp3;*.wav;*.wma;*.m4a;*.aac;*.flac;*.ogg;*.webm|MP3|*.mp3|All Files|*.*",
            Multiselect = true
        };
        if (dlg.ShowDialog() == true)
            AddPaths(dlg.FileNames);
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Select music folder" };
        if (dlg.ShowDialog() == true && !string.IsNullOrEmpty(dlg.FolderName))
        {
            var files = Directory.EnumerateFiles(dlg.FolderName, "*.*", SearchOption.AllDirectories)
                .Where(f => SupportedExts.Contains(Path.GetExtension(f).ToLowerInvariant()));
            AddPaths(files);
        }
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        _player.Stop();
        _isPlaying = false;
        _currentIndex = -1;
        _playlist.Clear();
        PlayPauseBtn.Content = "▶ Play";
        NowTitle.Text = "No track loaded";
        NowArtist.Text = "Add MP3 files or drag & drop";
        NowPath.Text = "";
        BadgeDuration.Text = "--:--";
        TimeCurrent.Text = "00:00";
        TimeTotal.Text = "00:00";
        SeekSlider.Value = 0;
        ArtEmoji.Text = "🎵";
        UpdateStats();
    }

    private void AddPaths(IEnumerable<string> paths)
    {
        int added = 0;
        foreach (var p in paths)
        {
            if (!File.Exists(p)) continue;
            var ext = Path.GetExtension(p).ToLowerInvariant();
            if (!SupportedExts.Contains(ext)) continue;
            if (_playlist.Any(t => t.FilePath.Equals(p, StringComparison.OrdinalIgnoreCase))) continue;

            var track = CreateTrack(p);
            _playlist.Add(track);
            added++;
        }
        UpdateStats();
        if (added > 0 && _currentIndex == -1)
        {
            PlaylistBox.SelectedIndex = 0;
            PlayAt(0);
        }
    }

    private static Track CreateTrack(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        // Try to parse "Artist - Title" or "01 - Artist - Title"
        string title = name;
        string artist = Path.GetFileName(Path.GetDirectoryName(path) ?? "") ?? "Unknown";
        if (string.IsNullOrWhiteSpace(artist) || artist == ".") artist = "Unknown";

        // Simple parse
        var parts = name.Split(" - ", StringSplitOptions.TrimEntries);
        if (parts.Length == 2)
        {
            artist = parts[0];
            title = parts[1];
        }
        else if (parts.Length >= 3)
        {
            // drop track number
            artist = parts[1];
            title = string.Join(" - ", parts.Skip(2));
        }

        return new Track
        {
            FilePath = path,
            Title = title,
            Subtitle = $"{artist} • {Path.GetFileName(path)}"
        };
    }

    private void UpdateStats()
    {
        StatsText.Text = $"  • {_playlist.Count} tracks";
        PlaylistHint.Visibility = _playlist.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---------- Playback ----------
    private void PlayAt(int index)
    {
        if (index < 0 || index >= _playlist.Count) return;
        _currentIndex = index;
        PlaylistBox.SelectedIndex = index;
        PlaylistBox.ScrollIntoView(PlaylistBox.SelectedItem);

        var track = _playlist[index];
        try
        {
            _player.Open(new Uri(track.FilePath, UriKind.Absolute));
            _player.Play();
            _isPlaying = true;
            PlayPauseBtn.Content = "⏸ Pause";
            NowTitle.Text = track.Title;
            NowArtist.Text = track.Subtitle;
            NowPath.Text = track.FilePath;
            BadgeFormat.Text = Path.GetExtension(track.FilePath).TrimStart('.').ToUpperInvariant();
            ArtEmoji.Text = "🎧";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Cannot play:\n{track.FilePath}\n\n{ex.Message}", "Playback error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e)
    {
        if (_playlist.Count == 0) { AddFiles_Click(sender, e); return; }

        if (_currentIndex == -1)
        {
            PlayAt(PlaylistBox.SelectedIndex >= 0 ? PlaylistBox.SelectedIndex : 0);
            return;
        }

        if (_isPlaying)
        {
            _player.Pause();
            _isPlaying = false;
            PlayPauseBtn.Content = "▶ Play";
            ArtEmoji.Text = "⏸️";
        }
        else
        {
            _player.Play();
            _isPlaying = true;
            PlayPauseBtn.Content = "⏸ Pause";
            ArtEmoji.Text = "🎧";
        }
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        _player.Stop();
        _isPlaying = false;
        PlayPauseBtn.Content = "▶ Play";
        ArtEmoji.Text = "⏹️";
        SeekSlider.Value = 0;
        TimeCurrent.Text = "00:00";
    }

    private void Next_Click(object sender, RoutedEventArgs e) => PlayNext();
    private void Prev_Click(object sender, RoutedEventArgs e) => PlayPrev();

    private void PlayNext()
    {
        if (_playlist.Count == 0) return;
        int next;
        if (ShuffleCheck.IsChecked == true)
            next = _rng.Next(_playlist.Count);
        else
            next = (_currentIndex + 1) % _playlist.Count;
        PlayAt(next);
    }

    private void PlayPrev()
    {
        if (_playlist.Count == 0) return;
        // if more than 3 sec in, restart current
        if (_player.Position.TotalSeconds > 3)
        {
            _player.Position = TimeSpan.Zero;
            return;
        }
        int prev = _currentIndex - 1;
        if (prev < 0) prev = _playlist.Count - 1;
        PlayAt(prev);
    }

    private void PlaylistBox_SelectionChanged(object sender, SelectionChangedEventArgs e) { }

    private void PlaylistBox_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (PlaylistBox.SelectedIndex >= 0)
            PlayAt(PlaylistBox.SelectedIndex);
    }

    // ---------- Events ----------
    private void Player_MediaOpened(object? sender, EventArgs e)
    {
        if (_player.NaturalDuration.HasTimeSpan)
        {
            var d = _player.NaturalDuration.TimeSpan;
            SeekSlider.Maximum = d.TotalSeconds;
            TimeTotal.Text = FormatTime(d);
            BadgeDuration.Text = FormatTime(d);
        }
    }

    private void Player_MediaEnded(object? sender, EventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            if (RepeatCheck.IsChecked == true)
            {
                _player.Position = TimeSpan.Zero;
                _player.Play();
            }
            else
            {
                PlayNext();
            }
        });
    }

    private void Player_MediaFailed(object? sender, ExceptionEventArgs e)
    {
        Dispatcher.Invoke(() =>
            MessageBox.Show($"Media failed:\n{e.ErrorException.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error));
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        if (_isDraggingSeek) return;
        if (_player.NaturalDuration.HasTimeSpan)
        {
            SeekSlider.Maximum = _player.NaturalDuration.TimeSpan.TotalSeconds;
            SeekSlider.Value = _player.Position.TotalSeconds;
            TimeCurrent.Text = FormatTime(_player.Position);
            TimeTotal.Text = FormatTime(_player.NaturalDuration.TimeSpan);
        }
        else
        {
            TimeCurrent.Text = FormatTime(_player.Position);
        }
    }

    private void SeekSlider_PreviewMouseDown(object sender, MouseButtonEventArgs e) => _isDraggingSeek = true;

    private void SeekSlider_PreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        _isDraggingSeek = false;
        _player.Position = TimeSpan.FromSeconds(SeekSlider.Value);
    }

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        _player.Volume = e.NewValue;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        var files = (string[])e.Data.GetData(DataFormats.FileDrop);
        var all = new List<string>();
        foreach (var f in files)
        {
            if (Directory.Exists(f))
                all.AddRange(Directory.EnumerateFiles(f, "*.*", SearchOption.AllDirectories).Where(x => SupportedExts.Contains(Path.GetExtension(x).ToLowerInvariant())));
            else if (File.Exists(f))
                all.Add(f);
        }
        AddPaths(all);
    }

    private static string FormatTime(TimeSpan t) => $"{(int)t.TotalMinutes:00}:{t.Seconds:00}";

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        _player.Close();
        base.OnClosed(e);
    }
}
