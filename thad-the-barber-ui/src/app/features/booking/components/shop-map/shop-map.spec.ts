import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Store, provideStore } from '@ngrx/store';
import { environment } from '../../../../../environments/environment';
import { TEST_SHOP } from '../../../../../testing/test-shop';
import * as ShopActions from '../../../shop/state/shop.actions';
import { shopFeature } from '../../../shop/state/shop.feature';
import { ShopMap } from './shop-map';

describe(
  'ShopMap',
  (): void => {
    const savedMapKey: string = environment.staticMapApiKey;
    const savedMapId: string = environment.staticMapId;

    afterEach((): void => {
      environment.staticMapApiKey = savedMapKey;
      environment.staticMapId = savedMapId;
    });

    function render(): HTMLElement {
      TestBed.configureTestingModule({ providers: [provideStore({ [shopFeature.name]: shopFeature.reducer })] });
      TestBed.inject<Store>(Store).dispatch(ShopActions.ShopInfoRequestSuccess({ shopInfo: TEST_SHOP }));
      const fixture: ComponentFixture<ShopMap> = TestBed.createComponent(ShopMap);
      fixture.detectChanges();
      return fixture.nativeElement as HTMLElement;
    }

    it(
      'shows the themed map and a directions link that opens in a new tab',
      (): void => {
        environment.staticMapApiKey = 'fake-static-map-key';
        environment.staticMapId = 'fake-map-id';

        const element: HTMLElement = render();
        const directions: HTMLAnchorElement | null = element.querySelector('[data-testid="get-directions"]');

        expect(element.querySelector('img')?.getAttribute('src')).toContain('map_id=fake-map-id');
        expect(directions?.getAttribute('href')).toContain('destination=');
        expect(directions?.getAttribute('target')).toBe('_blank');
      },
    );

    it(
      'leaves only the directions link while the map has no key, and again once the image fails',
      (): void => {
        environment.staticMapApiKey = '';
        environment.staticMapId = '';
        expect(render().querySelector('img')).toBeNull();

        TestBed.resetTestingModule();
        environment.staticMapApiKey = 'fake-static-map-key';
        environment.staticMapId = 'fake-map-id';
        const fixture: ComponentFixture<ShopMap> = TestBed.configureTestingModule({
          providers: [provideStore({ [shopFeature.name]: shopFeature.reducer })],
        }).createComponent(ShopMap);
        TestBed.inject<Store>(Store).dispatch(ShopActions.ShopInfoRequestSuccess({ shopInfo: TEST_SHOP }));
        fixture.detectChanges();
        const element: HTMLElement = fixture.nativeElement as HTMLElement;

        element.querySelector('img')?.dispatchEvent(new Event('error'));
        fixture.detectChanges();

        expect(element.querySelector('img')).toBeNull();
        expect(element.querySelector('[data-testid="get-directions"]')).not.toBeNull();
      },
    );
  },
);
