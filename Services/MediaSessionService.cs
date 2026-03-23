using System;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace HaloBar.Services
{
    public class MediaInfo
    {
        public string Title { get; set; } = "";
        public string Artist { get; set; } = "";
        public bool IsPlaying { get; set; }

        public bool HasMedia => !string.IsNullOrWhiteSpace(Title);
    }

    public class MediaSessionService
    {
        private GlobalSystemMediaTransportControlsSessionManager? _manager;

        public async Task InitializeAsync()
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        }

        private async Task<GlobalSystemMediaTransportControlsSession?> GetCurrentSessionAsync()
        {
            await InitializeAsync();
            return _manager?.GetCurrentSession();
        }

        public async Task<MediaInfo?> GetCurrentMediaInfoAsync()
        {
            var session = await GetCurrentSessionAsync();
            if (session is null)
                return null;

            try
            {
                var mediaProps = await session.TryGetMediaPropertiesAsync();
                var playbackInfo = session.GetPlaybackInfo();

                string title = mediaProps?.Title ?? "";
                string artist =
                    FirstNotEmpty(
                        mediaProps?.Artist,
                        mediaProps?.AlbumArtist,
                        mediaProps?.Subtitle) ?? "";

                return new MediaInfo
                {
                    Title = title,
                    Artist = artist,
                    IsPlaying =
                        playbackInfo?.PlaybackStatus ==
                        GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
                };
            }
            catch
            {
                return null;
            }
        }

        public async Task TogglePlayPauseAsync()
        {
            var session = await GetCurrentSessionAsync();
            if (session is null)
                return;

            try
            {
                await session.TryTogglePlayPauseAsync();
            }
            catch
            {
            }
        }

        public async Task NextAsync()
        {
            var session = await GetCurrentSessionAsync();
            if (session is null)
                return;

            try
            {
                await session.TrySkipNextAsync();
            }
            catch
            {
            }
        }

        public async Task PreviousAsync()
        {
            var session = await GetCurrentSessionAsync();
            if (session is null)
                return;

            try
            {
                await session.TrySkipPreviousAsync();
            }
            catch
            {
            }
        }

        private static string? FirstNotEmpty(params string?[] values)
        {
            foreach (var value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    return value.Trim();
            }

            return null;
        }
    }
}