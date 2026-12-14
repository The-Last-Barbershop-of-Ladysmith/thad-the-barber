import request from 'supertest';
import { afterAll, beforeAll, describe, expect, it } from 'vitest';
import { createFakeDist } from './fake-dist.mjs';

var fakeDist;
var app;

var LEGACY_FONT_PRELOAD = '<link rel="preload" as="font" crossorigin="anonymous" href="/media/icons-ABCD1234.eot?#iefix">';

function page(name) {
  return '<html><head>' + LEGACY_FONT_PRELOAD + '</head><body><app-root ngcspnonce="CSP_NONCE"></app-root><script nonce="CSP_NONCE"></script>' + name + '</body></html>';
}

function headerNonce(response) {
  return /'nonce-([^']+)'/.exec(response.headers['content-security-policy'])[1];
}

beforeAll(function() {
  fakeDist = createFakeDist({
    'index.html': page('home'),
    'index.csr.html': page('shell'),
    '404/index.html': page('not found'),
    'book/index.html': page('booking'),
    'contact/index.html': page('contact'),
    'assets/app.css': 'body {}',
    'csp-sources.json': JSON.stringify({
      'connect-src': ['https://api.example.com'],
      'img-src': ['https://media.example.com'],
    }),
  });
  app = fakeDist.app;
});

afterAll(function() {
  fakeDist.cleanup();
});

describe('pages', function() {
  it('serves a prerendered page', async function() {
    var response = await request(app).get('/');
    expect(response.status).toBe(200);
    expect(response.text).toContain('home');
  });

  it('serves /book as a prerendered page, with or without the trailing slash', async function() {
    for (var path of ['/book', '/book/']) {
      var response = await request(app).get(path);
      expect(response.status, path).toBe(200);
      expect(response.text, path).toContain('booking');
    }
  });

  it.each([
    '/book/manage',
    '/book/manage/',
    '/book/manage/made-up_Booking-1',
    '/book/manage/made%20up',
    '/book/manage/made-up-booking/reschedule',
  ])('serves the app shell for the client route %s', async function(path) {
    var response = await request(app).get(path);
    expect(response.status).toBe(200);
    expect(response.text).toContain('shell');
  });

  // /_test/error only exists with ERROR_TEST_ROUTE=true (error-page.test.mjs).
  it.each([
    '/nope',
    '/book/extra',
    '/book/manage/made-up-booking/extra',
    '/bookxmanage',
    '/404',
    '/../../etc',
    '/_test/error',
  ])('serves the not-found page with a 404 for %s', async function(path) {
    var response = await request(app).get(path);
    expect(response.status).toBe(404);
    expect(response.text).toContain('not found');
  });

  it('never serves the raw HTML files or the CSP sources', async function() {
    for (var path of ['/index.html', '/index.csr.html', '/404/index.html', '/csp-sources.json']) {
      var response = await request(app).get(path);
      expect(response.status, path).toBe(404);
      expect(response.text, path).not.toContain('CSP_NONCE');
    }
  });
});

describe('font preloads', function() {
  it.each(['/', '/book', '/nope'])('preloads the fonts and not the legacy file on %s', async function(path) {
    var response = await request(app).get(path);
    expect(response.text).toContain('href="/media/display-latin-ABCD1234.woff2"');
    expect(response.text).toContain('href="/media/body-latin-EFGH5678.woff2"');
    expect(response.text).not.toContain('.eot');
  });
});

describe('page CSP', function() {
  it('fills every placeholder with the nonce from the header', async function() {
    var response = await request(app).get('/');
    var nonce = headerNonce(response);
    expect(response.text).not.toContain('CSP_NONCE');
    expect(response.text).toContain('ngcspnonce="' + nonce + '"');
    expect(response.text).toContain('<script nonce="' + nonce + '">');
  });

  it('uses a new nonce for every request, on every page type', async function() {
    var nonces = new Set();
    for (var path of ['/', '/', '/book', '/nope']) {
      nonces.add(headerNonce(await request(app).get(path)));
    }
    expect(nonces.size).toBe(4);
  });

  it('is never cached', async function() {
    var response = await request(app).get('/');
    expect(response.headers['cache-control']).toBe('no-cache');
    expect(response.headers.etag).toBeUndefined();
  });

  it('takes its API and media origins from the build', async function() {
    var policy = (await request(app).get('/')).headers['content-security-policy'];
    expect(policy).toContain("connect-src 'self' https://api.example.com");
    expect(policy).toContain("img-src 'self' data: https://media.example.com");
  });
});

describe('static files', function() {
  it('serves them', async function() {
    var response = await request(app).get('/assets/app.css');
    expect(response.status).toBe(200);
  });

  it('returns a bare 404 for missing ones', async function() {
    var response = await request(app).get('/assets/missing.css');
    expect(response.status).toBe(404);
    expect(response.text).not.toContain('not found</body>');
  });
});

describe('contact page', function() {
  it('lets the contact page, and no other public page, preview a chosen photo from a blob: URL', async function() {
    var contact = await request(app).get('/contact');
    var booking = await request(app).get('/book');
    expect(contact.headers['content-security-policy']).toMatch(/img-src [^;]*blob:/);
    expect(contact.headers['content-security-policy']).not.toContain('accounts.google.com');
    expect(booking.headers['content-security-policy']).not.toContain('blob:');
  });
});

describe('admin pages', function() {
  it('serves the app shell for the admin pages', async function() {
    for (var path of ['/admin', '/admin/', '/admin/overview', '/admin/announcements', '/admin/announcements/new', '/admin/announcements/text', '/admin/announcements/3', '/admin/shop', '/admin/gallery', '/admin/bookings']) {
      var response = await request(app).get(path);
      expect(response.status, path).toBe(200);
      expect(response.text, path).toContain('shell');
    }
  });

  it("lets Google's sign-in work there, and tells search engines to stay away even in prod", async function() {
    var response = await request(app).get('/admin');
    expect(response.headers['content-security-policy']).toContain('https://accounts.google.com/gsi/');
    expect(response.headers['cross-origin-opener-policy']).toBe('same-origin-allow-popups');
    expect(response.headers['x-robots-tag']).toBe('noindex');
  });

  it("keeps Google's sign-in off every other page", async function() {
    for (var path of ['/', '/book', '/book/manage']) {
      var response = await request(app).get(path);
      expect(response.headers['content-security-policy'], path).not.toContain('accounts.google.com');
      expect(response.headers['cross-origin-opener-policy'], path).toBe('same-origin');
    }
  });

  it('does not treat other unknown paths under /admin as pages of the app', async function() {
    var response = await request(app).get('/admin/overview/extra');
    expect(response.status).toBe(404);
  });
});
