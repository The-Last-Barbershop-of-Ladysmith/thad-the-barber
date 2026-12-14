var crypto = require('crypto');

var NONCE_PLACEHOLDER = /(nonce=")CSP_NONCE(")/gi;
var STYLE_ATTRIBUTE = /\sstyle="([^"]*)"/g;
var HTML_ENTITY = /&(amp|quot|#39|lt|gt);/g;
var HTML_ENTITIES = { '&amp;': '&', '&quot;': '"', '&#39;': "'", '&lt;': '<', '&gt;': '>' };

function createNonce() {
  return crypto.randomBytes(16).toString('base64');
}

// Fills the Angular build's CSP_NONCE placeholder in ngCspNonce and every nonce attribute.
function applyNonce(html, nonce) {
  return html.replace(NONCE_PLACEHOLDER, '$1' + nonce + '$2');
}

// Prerendered pages keep style attributes from component bindings (PrimeNG's carousel). A nonce can't cover
// attributes, so the policy allows exactly these values by hash until Angular takes over and sets styles from script.
function styleAttributeHashes(html) {
  var values = new Set();
  for (var match of html.matchAll(STYLE_ATTRIBUTE)) {
    values.add(match[1].replace(HTML_ENTITY, function(entity) {
      return HTML_ENTITIES[entity];
    }));
  }
  return Array.from(values, function(value) {
    return "'sha256-" + crypto.createHash('sha256').update(value).digest('base64') + "'";
  });
}

// What Google Identity Services needs to draw its sign-in button and take the answer, from its CSP guide. Only admin
// pages get them: the public site never talks to accounts.google.com.
var GOOGLE_SIGN_IN = {
  'connect-src': 'https://accounts.google.com/gsi/',
  'frame-src': 'https://accounts.google.com/gsi/',
  'style-src': 'https://accounts.google.com/gsi/style',
};

// sources is the build's csp-sources.json. isAdminPage adds Google's sign-in sources; it and canPreviewPhotos (the admin
// pages and the contact page, where a photo is chosen) add blob: images, for the preview of a chosen photo.
function contentSecurityPolicy(nonce, sources, styleHashes = [], isAdminPage = false, canPreviewPhotos = isAdminPage) {
  var directives = {
    'default-src': ["'self'"],
    'script-src': ["'nonce-" + nonce + "'", "'strict-dynamic'"],
    'style-src': ["'self'", "'nonce-" + nonce + "'"],
    'img-src': ["'self'", 'data:'].concat(sources['img-src'] || []),
    'connect-src': ["'self'"].concat(sources['connect-src'] || [], 'https://www.google.com/recaptcha/'),
    'frame-src': [
      'https://www.google.com/recaptcha/',
      'https://recaptcha.google.com/recaptcha/',
    ],
    'frame-ancestors': ["'none'"],
    'object-src': ["'none'"],
    'base-uri': ["'self'"],
    'form-action': ["'self'"],
  };
  if (canPreviewPhotos) {
    // The gallery, announcement and contact uploads preview the chosen photo from a blob: URL before it is sent.
    directives['img-src'].push('blob:');
  }
  if (isAdminPage) {
    Object.entries(GOOGLE_SIGN_IN).forEach(function([name, source]) {
      directives[name].push(source);
    });
  }
  if (styleHashes.length > 0) {
    directives['style-src-attr'] = ["'unsafe-hashes'"].concat(styleHashes);
  }
  return serialize(directives);
}

// The error page has no inline code: its stylesheet, brand.css and fonts.css from the Angular build, the fonts and the logo are all same-origin.
function errorPagePolicy() {
  return serialize({
    'default-src': ["'none'"],
    'style-src': ["'self'"],
    'font-src': ["'self'"],
    'img-src': ["'self'"],
    'frame-ancestors': ["'none'"],
    'base-uri': ["'none'"],
    'form-action': ["'none'"],
  });
}

function serialize(directives) {
  return Object.entries(directives).map(function([name, values]) {
    return name + ' ' + values.join(' ');
  }).join('; ');
}

module.exports = { createNonce, applyNonce, styleAttributeHashes, contentSecurityPolicy, errorPagePolicy };
