import {
  ChangeDetectionStrategy,
  Component,
  input,
  InputSignal,
  output,
  OutputEmitterRef,
  Signal,
  computed,
  signal,
  viewChild,
  WritableSignal,
} from '@angular/core';
import { FileRemoveEvent, FileSelectEvent, FileUpload, FileUploadModule } from 'primeng/fileupload';
import { FileUploadPassThrough } from 'primeng/types/fileupload';

/**
 * Where photos are chosen: the whole box opens the file dialog, and a photo can be dropped on it. It only reports the
 * files; what is allowed and what happens next is the page's call. The chosen files stay listed until `clear()`. One
 * photo by default; with `maxPhotos` above 1 it takes several, and an "Add another" button shows once one is listed.
 */
@Component({
  selector: 'app-photo-upload',
  imports: [FileUploadModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './photo-upload.html',
  styleUrl: './photo-upload.scss',
})
export class PhotoUpload {
  /** The id of the element that names this field. */
  readonly labelledBy: InputSignal<string> = input.required<string>();
  readonly isDisabled: InputSignal<boolean> = input<boolean>(false);
  readonly maxPhotos: InputSignal<number> = input<number>(1);
  /** The file types the dialog offers, as in an input's `accept`; empty offers every file. */
  readonly accept: InputSignal<string> = input<string>('');
  /** The photo chosen or dropped, or null once it is removed from the list. */
  readonly photoChange: OutputEmitterRef<File | null> = output<File | null>();
  /** Every photo listed now, after each choice, removal or clear. */
  readonly photosChange: OutputEmitterRef<File[]> = output<File[]>();

  /**
   * The drop zone is the way in, so the toolbar with its Choose button is hidden and the zone fills the box; the
   * upload bar has nothing to show (the page sends the photo); and the remove button needs a name.
   */
  protected readonly isMultiple: Signal<boolean> = computed((): boolean => this.maxPhotos() > 1);
  protected readonly hasPhotos: WritableSignal<boolean> = signal(false);
  protected readonly fileUploadPassThrough: Signal<FileUploadPassThrough> = computed((): FileUploadPassThrough => ({
    header: { style: { display: this.isMultiple() && this.hasPhotos() ? 'flex' : 'none' } },
    content: { style: { padding: '0' } },
    pcProgressBar: { root: { style: { display: 'none' } } },
    pcFileRemoveButton: { root: { 'aria-label': this.isMultiple() ? 'Remove this photo' : 'Remove the chosen photo' } },
  }));

  private readonly fileUpload: Signal<FileUpload | undefined> = viewChild<FileUpload>('fileUpload');

  clear(): void {
    this.fileUpload()?.clear();
  }

  protected onFileSelect(event: FileSelectEvent): void {
    this.hasPhotos.set(true);
    this.photoChange.emit(event.currentFiles[0] ?? null);
    this.photosChange.emit([...event.currentFiles]);
  }

  /** Whether PrimeNG has dropped the removed file from its list yet isn't promised, so it is left out here. */
  protected onFileRemove(event: FileRemoveEvent): void {
    this.report(this.listed().filter((file: File): boolean => file !== event.file));
  }

  protected onFileClear(): void {
    this.report([]);
  }

  private report(files: File[]): void {
    this.hasPhotos.set(files.length > 0);
    this.photoChange.emit(files[0] ?? null);
    this.photosChange.emit(files);
  }

  private listed(): File[] {
    return [...(this.fileUpload()?.files ?? [])];
  }
}
