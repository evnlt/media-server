import type { LocalAudioTrack } from './local-tracks';

export function formatSize(bytes: number): string {
  if (bytes < 1024) {
    return `${bytes} B`;
  }

  const units = ['KB', 'MB', 'GB', 'TB'];
  let value = bytes / 1024;
  let unit = 0;
  while (value >= 1024 && unit < units.length - 1) {
    value /= 1024;
    unit++;
  }

  return `${value.toFixed(1)} ${units[unit]}`;
}

export function formatDuration(totalSeconds: number): string {
  const seconds = Math.round(totalSeconds);
  const h = Math.floor(seconds / 3600);
  const m = Math.floor((seconds % 3600) / 60);
  const s = String(seconds % 60).padStart(2, '0');
  if (h > 0) {
    return `${h}:${String(m).padStart(2, '0')}:${s}`;
  }

  return `${m}:${s}`;
}

export function formatAudioTrack(track: LocalAudioTrack, position: number): string {
  const name = [track.language, track.title].filter((part) => part !== null).join(' - ');
  const format = [track.codec, formatChannels(track.channels)].filter((part) => part !== null).join(', ');
  let label = `${position + 1}. ${name === '' ? 'Unnamed track' : name}`;
  if (format !== '') {
    label += ` (${format})`;
  }

  return track.isDefault ? `${label} [default]` : label;
}

function formatChannels(channels: number | null): string | null {
  switch (channels) {
    case null:
      return null;
    case 1:
      return 'mono';
    case 2:
      return 'stereo';
    case 6:
      return '5.1';
    case 8:
      return '7.1';
    default:
      return `${channels} ch`;
  }
}
