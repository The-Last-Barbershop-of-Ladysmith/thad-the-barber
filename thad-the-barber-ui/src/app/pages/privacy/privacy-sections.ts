import { LegalPartKind } from '../../shared/models/legal-part-kind.model';
import { LegalSection } from '../../shared/models/legal-section.model';

export const PRIVACY_SECTIONS: readonly LegalSection[] = [
  {
    label: 'What we collect',
    fragment: 'collect',
    paragraphs: [
      [
        { kind: LegalPartKind.Text, text: 'When you book with ' },
        { kind: LegalPartKind.ShopName },
        {
          kind: LegalPartKind.Text,
          text: ' on this site, we ask for your name, your phone number and the time you pick, and you can add a note for the barber. '
            + "That's all for a booking: there's no account and no payment.",
        },
      ],
    ],
  },
  {
    label: 'Why we collect it',
    fragment: 'why',
    paragraphs: [
      [
        {
          kind: LegalPartKind.Text,
          text: "Your name and phone book the appointment, so the shop knows who's coming and can reach you about it. "
            + 'Your note, if you write one, tells the barber what to expect, and you can change it from your booking link until the appointment starts. '
            + "We don't sell any of it. We use your phone for the shop's news texts only if you choose to get them.",
        },
      ],
    ],
  },
  {
    label: 'Booking texts',
    fragment: 'texts',
    paragraphs: [
      [
        {
          kind: LegalPartKind.Text,
          text: "After you book, the shop's booking system, Square, texts the phone number you gave to confirm your "
            + 'appointment, and may text a reminder before it. A text is sent only after you tick the box for it on '
            + 'the booking form, which starts unticked, and submit a booking with a phone number. You can book without '
            + 'ticking it. Booking texts never include promotions.',
        },
      ],
      [
        {
          kind: LegalPartKind.Text,
          text: 'Reply STOP to any of these texts to stop them. Reply HELP for help, or call or text ',
        },
        { kind: LegalPartKind.ShopName },
        { kind: LegalPartKind.Text, text: ' at ' },
        { kind: LegalPartKind.Phone },
        { kind: LegalPartKind.Text, text: '. Message and data rates may apply.' },
      ],
      [
        {
          kind: LegalPartKind.Text,
          text: 'Your number is used only for booking texts and, if you choose them, shop news texts. It is never '
            + 'shared or sold. If you ask to find your bookings, we also text a one-time code to that number, once '
            + 'for each request.',
        },
      ],
    ],
  },
  {
    label: 'Shop news texts',
    fragment: 'news-texts',
    paragraphs: [
      [
        {
          kind: LegalPartKind.Text,
          text: 'Separately from booking texts, you can choose to get news from the shop by text: openings, closures, '
            + 'special hours and offers, no more than 4 a month. You choose this with its own box on the booking '
            + 'form, which starts unticked, or on the text updates sign-up. You can book without ticking it.',
        },
      ],
      [
        {
          kind: LegalPartKind.Text,
          text: 'If you choose it, the shop keeps your phone number, the date you agreed and where you agreed '
            + '(the booking form or the sign-up) in a private list in its Azure storage, so the shop can send you '
            + 'its news and show that you agreed. The shop sends you one welcome text '
            + 'when you sign up. The list is never shared or sold. Reply NEWSOFF to any news text to '
            + 'stop the news only, or STOP to stop all texts from the shop, or call or text the shop to be taken off the list. Message and data rates may apply.',
        },
      ],
    ],
  },
  {
    label: "Where it's kept",
    fragment: 'where',
    paragraphs: [
      [
        {
          kind: LegalPartKind.Text,
          text: "Bookings go straight into Square, the shop's booking system. This site keeps no copy of its own, apart from the calendar copy below. "
            + "If you've booked before, your booking is linked to the customer record Square already has for your "
            + "phone number. Square's ",
        },
        {
          kind: LegalPartKind.ExternalLink,
          text: 'privacy notice',
          href: 'https://squareup.com/us/en/legal/general/privacy',
        },
        { kind: LegalPartKind.Text, text: ' covers how Square handles it.' },
      ],
      [
        {
          kind: LegalPartKind.Text,
          text: "To keep the shop's day in one place, each booking is also copied to the shop's own Google calendar: "
            + "your first name, your phone number, the service and the time. Only the shop's owner can see that "
            + "calendar. The copy is moved when your booking is moved and deleted when it's cancelled. Google's ",
        },
        {
          kind: LegalPartKind.ExternalLink,
          text: 'privacy policy',
          href: 'https://policies.google.com/privacy',
        },
        { kind: LegalPartKind.Text, text: ' covers how Google handles it.' },
      ],
    ],
  },
  {
    label: "How long it's kept",
    fragment: 'how-long',
    paragraphs: [
      [
        {
          kind: LegalPartKind.Text,
          text: "Your details stay in the shop's Square customer list until the shop removes them. "
            + 'To have your details corrected or deleted, call or text the shop.',
        },
      ],
    ],
  },
  {
    label: 'Contact messages',
    fragment: 'contact',
    paragraphs: [
      [
        {
          kind: LegalPartKind.Text,
          text: 'If you write to the shop from the contact page, we keep your message, your phone number and any '
            + 'photos you choose to add (up to three), so the shop can reply.',
        },
      ],
      [
        {
          kind: LegalPartKind.Text,
          text: "Each message is saved privately, with its photos, as files in the shop's Azure storage, and is used "
            + 'only to answer you or fix the problem. Every message also sends the shop an alert that names its '
            + 'file, never your phone number or photos. Messages are never shared or sold, and the shop '
            + 'keeps one until it removes it. To have yours deleted, call or text the shop.',
        },
      ],
    ],
  },
  {
    label: 'The bot check',
    fragment: 'bot',
    paragraphs: [
      [
        {
          kind: LegalPartKind.Text,
          text: "When you open the home page, the booking page, the contact page or a booking's manage link, Google "
            + "reCAPTCHA checks that you're a person, not a bot. It uses Google cookies and sends information "
            + 'about your device and how you use the page to Google. The Google ',
        },
        {
          kind: LegalPartKind.ExternalLink,
          text: 'Privacy Policy',
          href: 'https://policies.google.com/privacy',
        },
        { kind: LegalPartKind.Text, text: ' and ' },
        {
          kind: LegalPartKind.ExternalLink,
          text: 'Terms of Service',
          href: 'https://policies.google.com/terms',
        },
        { kind: LegalPartKind.Text, text: ' apply.' },
      ],
    ],
  },
  {
    label: 'The map',
    fragment: 'map',
    paragraphs: [
      [
        {
          kind: LegalPartKind.Text,
          text: 'The map on the home page comes from Google Maps, which may set Google cookies when it loads.',
        },
      ],
    ],
  },
  {
    label: 'Site statistics',
    fragment: 'stats',
    paragraphs: [
      [
        {
          kind: LegalPartKind.Text,
          text: 'To find errors and slow pages, the site records which pages are visited, how fast they load and '
            + 'the errors it hits, with Microsoft Azure Application Insights. It uses no cookies and never '
            + 'records names or phone numbers.',
        },
      ],
    ],
  },
  {
    label: 'Visitor analytics',
    fragment: 'analytics',
    paragraphs: [
      [
        {
          kind: LegalPartKind.Text,
          text: 'To understand how people find and use the site, it loads Google Tag Manager, which runs the shop\'s '
            + 'analytics tags. These may set Google cookies and send Google the pages you visit, your approximate '
            + 'location and information about your device. They never receive your name or phone number. The Google ',
        },
        {
          kind: LegalPartKind.ExternalLink,
          text: 'Privacy Policy',
          href: 'https://policies.google.com/privacy',
        },
        { kind: LegalPartKind.Text, text: ' covers how Google handles it. The shop\'s admin pages do not load it.' },
      ],
    ],
  },
  {
    label: 'Your browser',
    fragment: 'browser',
    paragraphs: [
      [
        {
          kind: LegalPartKind.Text,
          text: "The site saves the shop's details, such as its hours and address, in your browser so pages load "
            + 'faster. It never saves your name or phone number.',
        },
      ],
      [
        {
          kind: LegalPartKind.Text,
          text: 'After you book, you get a link to manage your appointment. Anyone with that link can reschedule '
            + 'or cancel it, so keep it to yourself. Your browser keeps an opened manage link in that tab\'s '
            + "history, so on a shared device, close the browser when you're done.",
        },
      ],
    ],
  },
  {
    label: 'Questions',
    fragment: 'questions',
    paragraphs: [
      [
        { kind: LegalPartKind.Text, text: 'Call or text ' },
        { kind: LegalPartKind.ShopName },
        { kind: LegalPartKind.Text, text: ' at ' },
        { kind: LegalPartKind.Phone },
        { kind: LegalPartKind.Text, text: ". If this policy changes, we'll update this page and the date above it." },
      ],
    ],
  },
];
