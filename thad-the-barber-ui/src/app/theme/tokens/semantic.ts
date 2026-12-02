import { TokenSection } from '@primeuix/themes';
import { alpha } from './alpha';

/**
 * Semantic tokens: give primitives a job (primary, surface, text, form fields...).
 * The site has a single dark look, so values are set directly rather than with light-dark().
 * `extend` holds brand-only tokens PrimeNG has no slot for; they become CSS variables
 * (for example `--p-brand-glass-blur`) that `tailwind/theme.css` exposes as utilities.
 */
export const semantic: TokenSection = {
  typography: { fontFamily: '{font.family.sans}', fontSize: '1rem' },

  transitionDuration: '0.25s',

  focusRing: {
    width: '2px',
    style: 'solid',
    color: '{primary.color}',
    offset: '2px',
    shadow: 'none',
  },

  primary: {
    50: '{copper.50}',
    100: '{copper.100}',
    200: '{copper.200}',
    300: '{copper.300}',
    400: '{copper.400}',
    500: '{copper.500}',
    600: '{copper.600}',
    700: '{copper.700}',
    800: '{copper.800}',
    900: '{copper.900}',
    950: '{copper.950}',
    color: '{copper.500}',
    contrastColor: '{espresso.950}',
    hoverColor: '{copper.300}',
    activeColor: '{copper.400}',
  },

  surface: {
    0: '{espresso.0}',
    50: '{espresso.50}',
    100: '{espresso.100}',
    200: '{espresso.200}',
    300: '{espresso.300}',
    400: '{espresso.400}',
    500: '{espresso.500}',
    600: '{espresso.600}',
    700: '{espresso.700}',
    800: '{espresso.800}',
    900: '{espresso.900}',
    950: '{espresso.950}',
  },

  text: {
    color: '{espresso.50}',
    hoverColor: '{espresso.0}',
    mutedColor: '{espresso.300}',
    hoverMutedColor: '{espresso.200}',
  },

  content: {
    background: alpha('{ink}', 76),
    hoverBackground: alpha('{espresso.50}', 6),
    borderColor: alpha('{copper.500}', 22),
    color: '{text.color}',
    hoverColor: '{text.hover.color}',
    borderRadius: '{border.radius.md}',
  },

  formField: {
    paddingX: '1.125rem',
    paddingY: '0.875rem',
    fontSize: '1rem',
    borderRadius: '{border.radius.md}',
    background: alpha('{espresso.50}', 6),
    filledBackground: alpha('{espresso.50}', 6),
    filledHoverBackground: alpha('{espresso.50}', 8),
    filledFocusBackground: alpha('{espresso.50}', 8),
    disabledBackground: alpha('{espresso.50}', 4),
    borderColor: alpha('{copper.500}', 60),
    hoverBorderColor: alpha('{copper.500}', 80),
    focusBorderColor: '{primary.color}',
    color: '{text.color}',
    disabledColor: '{espresso.600}',
    placeholderColor: '{espresso.400}',
    floatLabelColor: '{espresso.400}',
    floatLabelFocusColor: '{primary.color}',
    floatLabelActiveColor: '{espresso.400}',
    iconColor: '{espresso.400}',
    focusRing: {
      width: '2px',
      style: 'solid',
      color: '{primary.color}',
      offset: '2px',
      shadow: 'none',
    },
    shadow: 'none',
  },

  highlight: {
    background: alpha('{copper.500}', 14),
    focusBackground: alpha('{copper.500}', 24),
    color: '{copper.300}',
    focusColor: '{copper.200}',
  },

  mask: { background: 'rgba(8, 5, 3, 0.92)', color: '{espresso.200}' },

  overlay: {
    modal: {
      background: '{espresso.950}',
      borderColor: '{content.border.color}',
      borderRadius: '{border.radius.xl}',
      color: '{text.color}',
    },
    popover: {
      background: '{espresso.950}',
      borderColor: '{content.border.color}',
      color: '{text.color}',
    },
  },

  extend: {
    brand: {
      glass: {
        strongBackground: alpha('{ink}', 86),
        blur: '12px',
      },
      divider: alpha('{copper.500}', 15),
      hairline: alpha('{espresso.50}', 12),
      controlBackground: '#140d08',
      // The admin Bookings calendar's card (a slow fade) and its frosted sheets, which the mock sets between the page and
      // the control background.
      calendar: {
        backgroundStart: '#18120d',
        backgroundEnd: '#110c09',
        sheetBackground: 'rgb(26 19 14 / 0.94)',
      },
      footerBackground: 'rgb(7 5 4 / 0.92)',
      strip: { background: '#26180f', borderColor: alpha('{copper.500}', 22) },
      day: { openBackground: alpha('{espresso.50}', 16), closedBackground: alpha('{espresso.50}', 4) },
      // The content width the footer, the `page` utility and the 404 page share, and the gutter beside it.
      pageWidth: '75rem',
      pageGutter: '1.5rem',
      // The fixed announcement strip and header, plus a little air: how far down the first content starts, and how far
      // the page scrolls a focused element or an anchor clear of them.
      pageTopOffset: '9rem',
      // The flat tint behind every home section below the hero; the hero fades into it.
      pageTint: alpha('{espresso.950}', 84),
      header: { background: alpha('{ink}', 94), borderColor: alpha('{copper.500}', 12) },
      cta: {
        glow: `0 4px 24px -2px ${alpha('{copper.500}', 45)}`,
        glowHover: `0 6px 32px 0 ${alpha('{copper.500}', 60)}`,
      },
      info: '{sky}',
      success: '{mint}',
      warn: '{amber}',
      error: '{coral}',
      ease: 'cubic-bezier(0.2, 0.8, 0.2, 1)',
    },
  },
};
