import type { AudioTrack } from './api/media';

export type LocalAudioTrack = Omit<AudioTrack, 'streamIndex'>;

export interface LocalTracks {
  height: number;
  audioTracks: LocalAudioTrack[];
}

export async function readLocalTracks(file: File): Promise<LocalTracks | null> {
  const [{ default: mediaInfoFactory }, { default: wasmUrl }] = await Promise.all([
    import('mediainfo.js'),
    import('mediainfo.js/MediaInfoModule.wasm?url'),
  ]);
  const mediaInfo = await mediaInfoFactory({ format: 'object', locateFile: () => wasmUrl });

  try {
    const result = await mediaInfo.analyzeData(file.size, async (size, offset) => {
      return new Uint8Array(await file.slice(offset, offset + size).arrayBuffer());
    });
    const tracks = result.media?.track ?? [];

    const video = tracks.find((track) => track['@type'] === 'Video');
    if (!video || video['@type'] !== 'Video' || !video.Height) {
      return null;
    }

    const audioTracks: LocalAudioTrack[] = [];
    for (const track of tracks) {
      if (track['@type'] !== 'Audio') {
        continue;
      }

      audioTracks.push({
        language: track.Language ?? null,
        title: track.Title ?? null,
        codec: track.Format ?? null,
        channels: track.Channels ?? null,
        isDefault: track.Default === 'Yes',
      });
    }

    return { height: video.Height, audioTracks };
  } finally {
    mediaInfo.close();
  }
}
