import { ChangeDetectionStrategy, Component, Signal, WritableSignal, computed, inject, signal } from '@angular/core';
import { Store } from '@ngrx/store';
import { ButtonModule } from 'primeng/button';
import { environment } from '../../../../../environments/environment';
import { toStaticMapUrl } from '../../../../shared/utils/static-map.utils';
import { AppState } from '../../../../store/app.state';
import { shopFeature } from '../../../shop/state/shop.feature';

/** The shop on the themed map, above a button that opens directions; with no map the button stands alone. */
@Component({
  selector: 'app-shop-map',
  imports: [ButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './shop-map.html',
  styleUrl: './shop-map.scss',
})
export class ShopMap {
  private readonly store: Store<AppState> = inject<Store<AppState>>(Store);
  private readonly addressLine: Signal<string | null> = this.store.selectSignal(shopFeature.selectAddressLine);
  private readonly hasMapFailed: WritableSignal<boolean> = signal(false);

  protected readonly shopName: Signal<string> = this.store.selectSignal(shopFeature.selectShopName);
  protected readonly directionsUrl: Signal<string | null> = this.store.selectSignal(shopFeature.selectDirectionsUrl);
  protected readonly mapImageUrl: Signal<string | null> = computed((): string | null => {
    const addressLine: string | null = this.addressLine();
    if (addressLine === null || this.hasMapFailed()) {
      return null;
    }
    return toStaticMapUrl(
      addressLine,
      environment.staticMapApiKey,
      environment.staticMapId,
    );
  });

  protected hideMap(): void {
    this.hasMapFailed.set(true);
  }
}
