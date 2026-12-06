import { DOCUMENT } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  InputSignal,
  ModelSignal,
  OutputEmitterRef,
  Signal,
  afterNextRender,
  inject,
  input,
  model,
  output,
  viewChild,
} from '@angular/core';
import { FocusTrapModule } from 'primeng/focustrap';
import { GalleryModule } from 'primeng/gallery';
import { GalleryPhoto } from '../../models/gallery-photo.model';

/** The full-screen photo viewer, apart from the lookbook so its PrimeNG Gallery loads only when a print is opened. */
@Component({
  selector: 'app-gallery-lightbox',
  imports: [
    FocusTrapModule,
    GalleryModule,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './gallery-lightbox.html',
  styleUrl: './gallery-lightbox.scss',
})
export class GalleryLightbox {
  readonly photos: InputSignal<GalleryPhoto[]> = input.required<GalleryPhoto[]>();
  readonly activeIndex: ModelSignal<number> = model.required<number>();
  readonly closed: OutputEmitterRef<void> = output();

  private readonly document: Document = inject(DOCUMENT);
  private readonly host: ElementRef<HTMLElement> = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly lightbox: Signal<ElementRef<HTMLElement> | undefined> = viewChild('lightbox', { read: ElementRef<HTMLElement> });

  constructor() {
    inject(DestroyRef).onDestroy((): void => {
      this.host.nativeElement.remove();
    });
    afterNextRender((): void => {
      // The home page's section wrapper is its own stacking context, which keeps the viewer below the site header.
      this.document.body.appendChild(this.host.nativeElement);
      this.lightbox()?.nativeElement.focus();
    });
  }
}
