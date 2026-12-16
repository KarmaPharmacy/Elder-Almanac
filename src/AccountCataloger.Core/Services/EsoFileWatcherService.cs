using System;
using System.IO;
using System.Threading;

namespace AccountCataloger.Core.Services
{
    public sealed class EsoFileWatcherService : IDisposable
    {
        private readonly string _filePath;
        private readonly string _fileName;
        private readonly int _debounceMs;
        private readonly FileSystemWatcher? _watcher;
        private readonly Timer _debounceTimer;
        private readonly object _gate = new object();
        private volatile bool _disposed;

        public event EventHandler<string>? FileUpdated;

        public EsoFileWatcherService(string filePath, int debounceMs = 450)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path cannot be empty.", nameof(filePath));

            _filePath = Path.GetFullPath(filePath);
            _fileName = Path.GetFileName(_filePath);
            _debounceMs = Math.Max(50, debounceMs);
            _debounceTimer = new Timer(OnDebounceElapsed, null, Timeout.Infinite, Timeout.Infinite);

            string? dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
            {
                _watcher = new FileSystemWatcher(dir)
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
                    IncludeSubdirectories = false,
                    EnableRaisingEvents = true,
                };
                _watcher.Changed += OnFsChanged;
                _watcher.Created += OnFsChanged;
                _watcher.Renamed += OnFsRenamed;
            }
        }

        private void OnFsChanged(object sender, FileSystemEventArgs e)
        {
            if (string.Equals(e.Name, _fileName, StringComparison.OrdinalIgnoreCase))
                ScheduleTrigger();
        }

        private void OnFsRenamed(object sender, RenamedEventArgs e)
        {
            if (string.Equals(e.Name, _fileName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(e.FullPath, _filePath, StringComparison.OrdinalIgnoreCase))
            {
                ScheduleTrigger();
            }
        }

        private void ScheduleTrigger()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _debounceTimer.Change(_debounceMs, Timeout.Infinite);
            }
        }

        private void OnDebounceElapsed(object? state)
        {
            lock (_gate)
            {
                if (_disposed) return;
            }
            FileUpdated?.Invoke(this, _filePath);
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
            }

            if (_watcher != null)
            {
                _watcher.EnableRaisingEvents = false;
                _watcher.Changed -= OnFsChanged;
                _watcher.Created -= OnFsChanged;
                _watcher.Renamed -= OnFsRenamed;
                _watcher.Dispose();
            }

            _debounceTimer.Dispose();
        }
    }
}
