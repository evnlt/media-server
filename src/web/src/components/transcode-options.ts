import { getTranscodeChoices, startTranscode } from '../api/media';
import { formatAudioTrack } from '../format';

// The menu shown for an upload that waits for its resolution and audio track before it is converted.
export function renderTranscodeOptions(mediaFileId: string, onStarted: () => void): HTMLFormElement {
  const form = document.createElement('form');
  form.className = 'transcode-options';
  form.innerHTML = `
    <label>Resolution <select name="height" disabled></select></label>
    <label>Audio <select name="audio" disabled></select></label>
    <button type="submit" disabled>Convert</button>
    <p class="status" role="status">Loading options...</p>
  `;

  const height = form.querySelector<HTMLSelectElement>('select[name="height"]')!;
  const audio = form.querySelector<HTMLSelectElement>('select[name="audio"]')!;
  const submit = form.querySelector<HTMLButtonElement>('button')!;
  const status = form.querySelector<HTMLElement>('.status')!;

  function show(message: string, isError: boolean): void {
    status.textContent = message;
    status.classList.toggle('error', isError);
  }

  async function load(): Promise<void> {
    try {
      const choices = await getTranscodeChoices(mediaFileId);
      height.replaceChildren(
        ...choices.heights.map((value) => new Option(value === choices.sourceHeight ? `${value}p (original)` : `${value}p`, String(value))),
      );

      if (choices.audioTracks.length === 0) {
        audio.replaceChildren(new Option('No audio in this file', ''));
      } else {
        audio.replaceChildren(...choices.audioTracks.map((track, position) => new Option(formatAudioTrack(track, position), String(track.streamIndex))));
        const preferred = choices.audioTracks.find((track) => track.isDefault) ?? choices.audioTracks[0];
        audio.value = String(preferred.streamIndex);
        audio.disabled = false;
      }

      height.disabled = false;
      submit.disabled = false;
      show('', false);
    } catch (error) {
      show(error instanceof Error ? error.message : 'Could not load the options.', true);
    }
  }

  form.addEventListener('submit', async (event) => {
    event.preventDefault();

    submit.disabled = true;
    show('Starting...', false);
    try {
      await startTranscode(mediaFileId, Number(height.value), audio.value === '' ? null : Number(audio.value));
      onStarted();
    } catch (error) {
      show(error instanceof Error ? error.message : 'Could not start the conversion.', true);
      submit.disabled = false;
    }
  });

  void load();

  return form;
}
