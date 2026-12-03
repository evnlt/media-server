import { getTranscodeHeights, uploadMedia, type UploadChoices } from '../api/media';
import { formatAudioTrack, formatSize } from '../format';
import { readLocalTracks } from '../local-tracks';

export function renderUploadForm(container: HTMLElement, onUploaded: () => void): void {
  container.innerHTML = `
    <form id="upload-form">
      <label>File <input id="upload-file" name="file" type="file" required /></label>
      <div id="upload-options" class="transcode-options" hidden>
        <label>Resolution <select id="upload-height"></select></label>
        <label>Audio <select id="upload-audio"></select></label>
      </div>
      <p id="upload-options-status" class="status"></p>
      <button id="upload-submit" type="submit">Upload</button>
      <progress id="upload-progress" max="100" value="0" hidden></progress>
      <p id="upload-status" class="status" role="status"></p>
    </form>
  `;

  const form = container.querySelector<HTMLFormElement>('#upload-form')!;
  const input = container.querySelector<HTMLInputElement>('#upload-file')!;
  const options = container.querySelector<HTMLElement>('#upload-options')!;
  const height = container.querySelector<HTMLSelectElement>('#upload-height')!;
  const audio = container.querySelector<HTMLSelectElement>('#upload-audio')!;
  const optionsStatus = container.querySelector<HTMLElement>('#upload-options-status')!;
  const submit = container.querySelector<HTMLButtonElement>('#upload-submit')!;
  const progress = container.querySelector<HTMLProgressElement>('#upload-progress')!;
  const status = container.querySelector<HTMLElement>('#upload-status')!;
  // Bumped on every pick so a slow read of a previous file can't overwrite the menu of the current one.
  let readId = 0;
  let hasChoices = false;

  function show(message: string, isError: boolean): void {
    status.textContent = message;
    status.classList.toggle('error', isError);
  }

  function resetOptions(): void {
    readId++;
    hasChoices = false;
    options.hidden = true;
    height.replaceChildren();
    audio.replaceChildren();
    optionsStatus.textContent = '';
  }

  async function readOptions(file: File): Promise<void> {
    const id = ++readId;
    submit.disabled = true;
    optionsStatus.textContent = 'Reading tracks...';

    try {
      const tracks = await readLocalTracks(file);
      const heights = tracks ? await getTranscodeHeights(tracks.height) : null;
      if (id !== readId) {
        return;
      }

      if (!tracks || !heights) {
        optionsStatus.textContent = "Couldn't read this file's tracks here; choose them after the upload.";
        return;
      }

      height.replaceChildren(
        ...heights.map((value) => new Option(value === tracks.height ? `${value}p (original)` : `${value}p`, String(value))),
      );

      if (tracks.audioTracks.length === 0) {
        audio.replaceChildren(new Option('No audio in this file', ''));
        audio.disabled = true;
      } else {
        audio.replaceChildren(...tracks.audioTracks.map((track, position) => new Option(formatAudioTrack(track, position), String(position))));
        const preferred = tracks.audioTracks.findIndex((track) => track.isDefault);
        audio.value = String(Math.max(preferred, 0));
        audio.disabled = false;
      }

      hasChoices = true;
      options.hidden = false;
      optionsStatus.textContent = '';
    } catch {
      if (id === readId) {
        optionsStatus.textContent = "Couldn't read this file's tracks here; choose them after the upload.";
      }
    } finally {
      if (id === readId) {
        submit.disabled = false;
      }
    }
  }

  function choices(): UploadChoices | null {
    if (!hasChoices) {
      return null;
    }

    return { height: Number(height.value), audioTrack: audio.value === '' ? null : Number(audio.value) };
  }

  input.addEventListener('change', () => {
    resetOptions();
    const file = input.files?.[0];
    if (file) {
      void readOptions(file);
    } else {
      submit.disabled = false;
    }
  });

  form.addEventListener('submit', async (event) => {
    event.preventDefault();

    const file = input.files?.[0];
    if (!file) {
      return;
    }

    submit.disabled = true;
    progress.value = 0;
    progress.hidden = false;
    show('Uploading... 0%', false);

    try {
      const media = await uploadMedia(file, choices(), (fraction) => {
        const percent = Math.round(fraction * 100);
        progress.value = percent;
        show(`Uploading... ${percent}%`, false);
      });
      const uploaded = `Uploaded ${media.fileName} (${formatSize(media.sizeBytes)})`;
      if (media.status === 'Queued') {
        show(`${uploaded}. Converting in the background.`, false);
      } else if (media.status === 'AwaitingOptions') {
        show(`${uploaded}. Choose its resolution and audio track in the library.`, false);
      } else if (media.status === 'Failed') {
        show(`${uploaded}, but it can't be converted: ${media.failureReason ?? 'unknown reason'}`, true);
      } else {
        show(`${uploaded} - ${media.status}`, false);
      }

      form.reset();
      resetOptions();
      onUploaded();
    } catch (error) {
      show(error instanceof Error ? error.message : 'Upload failed.', true);
    } finally {
      submit.disabled = false;
      progress.hidden = true;
    }
  });
}
