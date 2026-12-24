import { ManagedBooking } from '../dtos/managed-booking.dto';

interface CalendarShop {
  name: string;
  venueName: string | null;
  addressLine: string | null;
  slotMinutes: number;
  serviceName: string;
  /** A Google Maps directions link, put in the description because calendar apps only link plain URLs there. */
  directionsUrl: string | null;
}

/** iCalendar lines end in CRLF (RFC 5545 §3.1). */
const LINE_BREAK: string = '\r\n';

/** Longer lines fold onto continuation lines that start with a space (RFC 5545 §3.1). */
const MAX_LINE_OCTETS: number = 75;

const encoder: TextEncoder = new TextEncoder();

/**
 * An .ics file holding one appointment at the shop, for one slot, in UTC, with the link to change or cancel it. The
 * event is titled with the Square service's name; without one it falls back to the shop's name.
 */
export function toIcsFile(
  booking: Pick<ManagedBooking, 'id' | 'startAt'>,
  shop: CalendarShop,
  manageLink: string,
  now: Date = new Date(),
): string {
  const startAt: Date = new Date(booking.startAt);
  const endAt: Date = new Date(startAt.getTime() + shop.slotMinutes * 60_000);
  const descriptionLines: string[] = [
    `Change or cancel: ${manageLink}`,
    ...(shop.directionsUrl ? [`Directions: ${shop.directionsUrl}`] : []),
  ];
  const location: string = [shop.venueName, shop.addressLine].filter(Boolean).join(', ');
  const locationLines: string[] = shop.addressLine ? [`LOCATION:${escapeText(location)}`] : [];
  const lines: string[] = [
    'BEGIN:VCALENDAR',
    'VERSION:2.0',
    'PRODID:-//Thad The Barber//Booking//EN',
    'METHOD:PUBLISH',
    'BEGIN:VEVENT',
    `UID:${booking.id}@thad-the-barber`,
    `DTSTAMP:${toIcsDateTime(now)}`,
    `DTSTART:${toIcsDateTime(startAt)}`,
    `DTEND:${toIcsDateTime(endAt)}`,
    `SUMMARY:${escapeText(shop.serviceName || `Appointment at ${shop.name}`)}`,
    ...locationLines,
    `DESCRIPTION:${escapeText(descriptionLines.join('\n'))}`,
    `URL:${manageLink}`,
    'END:VEVENT',
    'END:VCALENDAR',
  ];
  return lines.map(foldLine).join(LINE_BREAK) + LINE_BREAK;
}

/** 2026-10-03T20:30:00.000Z → "20261003T203000Z" */
function toIcsDateTime(instant: Date): string {
  return instant.toISOString().replace(/[-:]/g, '').replace(/\.\d{3}/, '');
}

/** Backslashes, semicolons, commas and line breaks are escaped in text values (RFC 5545 §3.3.11). */
function escapeText(text: string): string {
  return text
    .replace(/\\/g, '\\\\')
    .replace(/;/g, '\\;')
    .replace(/,/g, '\\,')
    .replace(/\r?\n/g, '\\n');
}

/** Folds by UTF-8 octets, never splitting a character; continuation lines lose one octet to their leading space. */
function foldLine(line: string): string {
  const parts: string[] = [];
  let part: string = '';
  let partOctets: number = 0;
  let maxOctets: number = MAX_LINE_OCTETS;
  for (const character of line) {
    const characterOctets: number = encoder.encode(character).length;
    const isPartFull: boolean = partOctets + characterOctets > maxOctets;
    if (isPartFull) {
      parts.push(part);
      part = '';
      partOctets = 0;
      maxOctets = MAX_LINE_OCTETS - 1;
    }
    part += character;
    partOctets += characterOctets;
  }
  parts.push(part);
  return parts.join(`${LINE_BREAK} `);
}
