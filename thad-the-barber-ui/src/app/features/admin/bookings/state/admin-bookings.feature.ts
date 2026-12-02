import { MemoizedSelector, createFeature, createSelector } from '@ngrx/store';
import { FeatureSelectors } from '../../../../shared/models/ngrx.models';
import { RequestStatus } from '../../../../shared/models/request.models';
import { adminBookingsReducer } from './admin-bookings.reducer';
import { AdminBookingsState } from './admin-bookings.state';

// eslint-disable-next-line @typescript-eslint/consistent-type-definitions -- extraSelectors needs a type alias.
export type AdminBookingsExtraSelectors = {
  selectIsLoading: MemoizedSelector<object, boolean>;
  selectIsFirstLoad: MemoizedSelector<object, boolean>;
  selectIsSubmitting: MemoizedSelector<object, boolean>;
  selectIsSubmitted: MemoizedSelector<object, boolean>;
};

export const adminBookingsFeatureKey: 'adminBookings' = 'adminBookings' as const;

/** Registered with the Bookings route, so the public site never loads it. Not saved: nothing about a booking stays on the device (BR-22). */
// eslint-disable-next-line @typescript-eslint/typedef -- NgRx does not export the Feature type.
export const adminBookingsFeature = createFeature({
  name: adminBookingsFeatureKey,
  reducer: adminBookingsReducer,
  extraSelectors: (
    { selectLoadStatus, selectSubmitStatus }: FeatureSelectors<AdminBookingsState>,
  ): AdminBookingsExtraSelectors => ({
    selectIsLoading: createSelector(
      selectLoadStatus,
      (loadStatus: RequestStatus): boolean => loadStatus === RequestStatus.Pending,
    ),
    selectIsFirstLoad: createSelector(
      selectLoadStatus,
      (loadStatus: RequestStatus): boolean => loadStatus === RequestStatus.Idle || loadStatus === RequestStatus.Pending,
    ),
    selectIsSubmitting: createSelector(
      selectSubmitStatus,
      (submitStatus: RequestStatus): boolean => submitStatus === RequestStatus.Pending,
    ),
    selectIsSubmitted: createSelector(
      selectSubmitStatus,
      (submitStatus: RequestStatus): boolean => submitStatus === RequestStatus.Success,
    ),
  }),
});
