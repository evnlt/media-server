export type MediaStatus = 'Uploading' | 'AwaitingOptions' | 'Queued' | 'Transcoding' | 'Ready' | 'Failed' | 'Missing';

export interface MediaFile {
  id: string;
  fileName: string;
  sizeBytes: number;
  durationSeconds: number | null;
  status: MediaStatus;
  progressPercent: number | null;
  failureReason: string | null;
  createdAt: string;
}

export interface AudioTrack {
  streamIndex: number;
  language: string | null;
  title: string | null;
  codec: string | null;
  channels: number | null;
  isDefault: boolean;
}

export interface TranscodeChoices {
  sourceHeight: number;
  heights: number[];
  audioTracks: AudioTrack[];
}

export async function listMedia(): Promise<MediaFile[]> {
  const response = await fetch('/api/media');
  if (!response.ok) {
    throw new Error(response.status === 401 ? 'Session expired. Log in again.' : `Could not load the library (${response.status}).`);
  }

  return response.json();
}

export async function getTranscodeChoices(id: string): Promise<TranscodeChoices> {
  const response = await fetch(`/api/media/${encodeURIComponent(id)}/transcode-options`);
  if (!response.ok) {
    throw new Error(await describeResponse(response, 'Could not load the options'));
  }

  return response.json();
}

export async function startTranscode(id: string, height: number, audioStreamIndex: number | null): Promise<MediaFile> {
  const response = await fetch(`/api/media/${encodeURIComponent(id)}/transcode`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ height, audioStreamIndex }),
  });
  if (!response.ok) {
    throw new Error(await describeResponse(response, 'Could not start the conversion'));
  }

  return response.json();
}

async function describeResponse(response: Response, fallback: string): Promise<string> {
  if (response.status === 401) {
    return 'Session expired. Log in again.';
  }

  try {
    const problem = (await response.json()) as { title?: string; detail?: string };
    return problem.detail ?? problem.title ?? `${fallback} (${response.status}).`;
  } catch {
    return `${fallback} (${response.status}).`;
  }
}

export async function getTranscodeHeights(sourceHeight: number): Promise<number[]> {
  const response = await fetch(`/api/media/transcode-heights?sourceHeight=${encodeURIComponent(sourceHeight)}`);
  if (!response.ok) {
    throw new Error(await describeResponse(response, 'Could not load the resolutions'));
  }

  return response.json();
}

// audioTrack is the position among the file's audio tracks, null when it has none.
export interface UploadChoices {
  height: number;
  audioTrack: number | null;
}

// XMLHttpRequest rather than fetch: fetch can't report upload progress.
// Choices go in the query string because the server streams the file part as it arrives.
export function uploadMedia(file: File, choices: UploadChoices | null, onProgress: (fraction: number) => void): Promise<MediaFile> {
  return new Promise((resolve, reject) => {
    const form = new FormData();
    form.append('file', file);

    const xhr = new XMLHttpRequest();
    const query = new URLSearchParams();
    if (choices) {
      query.set('height', String(choices.height));
      if (choices.audioTrack !== null) {
        query.set('audioTrack', String(choices.audioTrack));
      }
    }

    xhr.open('POST', query.size > 0 ? `/api/media?${query}` : '/api/media');

    xhr.upload.addEventListener('progress', (event) => {
      if (event.lengthComputable) {
        onProgress(event.loaded / event.total);
      }
    });

    xhr.addEventListener('load', () => {
      if (xhr.status === 201) {
        resolve(JSON.parse(xhr.responseText) as MediaFile);
        return;
      }

      reject(new Error(describeFailure(xhr)));
    });
    xhr.addEventListener('error', () => reject(new Error('Network error.')));
    xhr.addEventListener('abort', () => reject(new Error('Upload cancelled.')));

    xhr.send(form);
  });
}

function describeFailure(xhr: XMLHttpRequest): string {
  if (xhr.status === 401) {
    return 'Session expired. Log in again.';
  }

  try {
    const problem = JSON.parse(xhr.responseText) as { title?: string; detail?: string };
    return problem.detail ?? problem.title ?? `Upload failed (${xhr.status}).`;
  } catch {
    return `Upload failed (${xhr.status}).`;
  }
}

export function streamUrl(id: string): string {
  return `/api/media/${encodeURIComponent(id)}/stream`;
}

export function downloadUrl(id: string): string {
  return `/api/media/${encodeURIComponent(id)}/download`;
}
