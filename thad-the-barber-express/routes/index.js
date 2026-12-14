var express = require('express');
var fs = require('fs');
var path = require('path');
var angularDist = require('../lib/angular-dist');
var csp = require('../lib/content-security-policy');
var fontPreload = require('../lib/font-preload');
var { createSiteData } = require('../lib/site-data');
var structuredData = require('../lib/structured-data');

var router = express.Router();

var cspSources = JSON.parse(fs.readFileSync(path.join(angularDist, 'csp-sources.json'), 'utf8'));
var fontHrefs = JSON.parse(fs.readFileSync(path.join(angularDist, 'font-preloads.json'), 'utf8'));
var getSiteData = createSiteData(process.env.API_ORIGIN);
var cspHeader = process.env.CSP_REPORT_ONLY === 'true' ? 'Content-Security-Policy-Report-Only' : 'Content-Security-Policy';

// Client-rendered routes, served the app shell with a 200, from the app's CLIENT_ROUTES (client-routes.json, written by
// the UI's post-build hook). A :param matches any one path segment. Prerendered pages need no entry: their file is the
// route.
var clientRoutes = JSON.parse(fs.readFileSync(path.join(angularDist, 'client-routes.json'), 'utf8'))
  .map(function(route) {
    var pattern = route.split('/').map(function(segment) {
      return segment.startsWith(':') ? '[^/]+' : segment.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
    }).join('\\/');
    return new RegExp('^\\/' + pattern + '$');
  });

function isAdminRoute(route) {
  return route === '/admin' || route.startsWith('/admin/');
}

function isClientRoute(route) {
  return clientRoutes.some(function(clientRoute) {
    return clientRoute.test(route);
  });
}

var ONE_YEAR_SECONDS = 365 * 24 * 60 * 60;
var ONE_DAY_SECONDS = 24 * 60 * 60;
// Angular's output hashing names files like main-LDA72QPD.js or media/primeicons-S6ICFECY.eot.
var HASHED_FILE = /-[A-Z0-9]{8}\.[a-z0-9]+$/;
var VERSIONED_FILE = /-v\d+\.[a-z0-9]+$/;

// Hashed files never change under their name, and neither do files named with a version (the share images,
// og-v1.jpg: a new image gets a new version). Unhashed images and frames under assets/ can wait a day for an update;
// anything else unhashed (favicon, a development build's main.js) is checked on every use.
function cacheControl(res, filePath) {
  var fileName = path.basename(filePath);
  if (HASHED_FILE.test(fileName) || VERSIONED_FILE.test(fileName)) {
    res.set('Cache-Control', 'public, max-age=' + ONE_YEAR_SECONDS + ', immutable');
  } else if (path.relative(angularDist, filePath).split(path.sep)[0] === 'assets') {
    res.set('Cache-Control', 'public, max-age=' + ONE_DAY_SECONDS);
  } else {
    res.set('Cache-Control', 'no-cache');
  }
}

var serveStatic = express.static(angularDist, { index: false, redirect: false, setHeaders: cacheControl });

// HTML only goes out through sendPage, which fills in the CSP nonce; the raw files carry a placeholder.
router.use(function(req, res, next) {
  if (path.extname(req.path) === '.html' || req.path === '/csp-sources.json') {
    return next();
  }
  serveStatic(req, res, next);
});

function loadPage(file) {
  var html = fontPreload.applyFontPreloads(fs.readFileSync(path.join(angularDist, file), 'utf8'), fontHrefs);
  return { html: html, styleHashes: csp.styleAttributeHashes(html) };
}

function routeOf(file) {
  var dir = path.dirname(file);
  return dir === '.' ? '/' : '/' + dir.split(path.sep).join('/');
}

// The build never changes while the server runs, so every page is read and hashed once.
var pages = new Map(fs.readdirSync(angularDist, { recursive: true })
  .filter(function(file) {
    return path.basename(file) === 'index.html' && routeOf(file) !== '/404';
  })
  .map(function(file) {
    return [routeOf(file), loadPage(file)];
  }));
var appShell = fs.existsSync(path.join(angularDist, 'index.csr.html')) ? loadPage('index.csr.html') : null;
var notFoundPage = loadPage(path.join('404', 'index.html'));

// Every HTML response gets a fresh nonce and the matching header, and is never cached, which would replay a nonce.
function sendPage(res, status, page, isAdminPage = false, canPreviewPhotos = isAdminPage) {
  var nonce = csp.createNonce();
  res.removeHeader('Content-Security-Policy');
  if (isAdminPage) {
    // Google's sign-in opens a popup that reports back to this page, which the default same-origin policy would cut off.
    // The admin area is never for search engines, in prod too.
    res.set('Cross-Origin-Opener-Policy', 'same-origin-allow-popups').set('X-Robots-Tag', 'noindex');
  }
  res.status(status)
    .set(cspHeader, csp.contentSecurityPolicy(nonce, cspSources, page.styleHashes, isAdminPage, canPreviewPhotos))
    .set('Cache-Control', 'no-cache')
    .type('html')
    .send(csp.applyNonce(page.html, nonce));
}

// The home page carries the shop's structured data, built from the API at request time so Square's hours and address
// never need editing here.
async function homePageWithStructuredData(page) {
  var pageUrl = structuredData.canonicalUrlOf(page.html);
  var siteData = pageUrl ? await getSiteData() : null;
  if (!siteData) {
    return page;
  }
  try {
    var hairSalon = structuredData.buildHairSalon(siteData.shop, siteData.reviews, pageUrl);
    return { html: structuredData.injectJsonLd(page.html, hairSalon), styleHashes: page.styleHashes };
  } catch (error) {
    console.error('Structured data: building it failed:', error.message);
    return page;
  }
}

router.get('/{*splat}', async function(req, res, next) {
  if (path.extname(req.path)) {
    return next();
  }
  var route = req.path.length > 1 ? req.path.replace(/\/+$/, '') : req.path;
  if (pages.has(route)) {
    var page = pages.get(route);
    if (route === '/') {
      page = await homePageWithStructuredData(page);
    }
    return sendPage(res, 200, page, false, route === '/contact');
  }
  if (appShell && isClientRoute(route)) {
    return sendPage(res, 200, appShell, isAdminRoute(route));
  }
  sendPage(res, 404, notFoundPage);
});

module.exports = router;
