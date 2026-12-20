function makeLogo(name, index) {
  var safeName = String(name || '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  var id = 'lg' + String(index == null ? 'x' : index).replace(/[^a-zA-Z0-9_-]/g, '');
  var idx = (index === '' || index === null || index === undefined) ? -1 : Number(index);

  function star(cx, cy, r, fill) {
    var ri = r * 0.44;
    var pts = [];
    for (var i = 0; i < 10; i++) {
      var a = (-90 + i * 36) * Math.PI / 180;
      var rad = i % 2 === 0 ? r : ri;
      pts.push((cx + rad * Math.cos(a)).toFixed(1) + ',' + (cy + rad * Math.sin(a)).toFixed(1));
    }
    return '<polygon points="' + pts.join(' ') + '" fill="' + fill + '"/>';
  }

  function wrap(defs, body) {
    return (
      '<svg xmlns="http://www.w3.org/2000/svg" width="112" height="64" viewBox="0 0 112 64" role="img" aria-label="' + safeName + '">' +
      '<defs>' +
      '<clipPath id="' + id + 'c"><rect width="112" height="64" rx="10"/></clipPath>' +
      defs +
      '</defs>' +
      '<g clip-path="url(#' + id + 'c)">' + body + '</g>' +
      '<rect x="0.5" y="0.5" width="111" height="63" rx="9.5" fill="none" stroke="rgba(255,255,255,0.16)"/>' +
      '</svg>'
    );
  }

  var f = 'font-family="Arial,sans-serif"';
  var bgDefs = '';
  var content = '';

  switch (idx) {
    case 0:
      bgDefs =
        '<linearGradient id="' + id + 'g" x1="0" y1="0" x2="1" y2="1">' +
        '<stop offset="0%" stop-color="#1A1A1D"/><stop offset="100%" stop-color="#070708"/>' +
        '</linearGradient>';
      content =
        '<rect width="112" height="64" fill="url(#' + id + 'g)"/>' +
        '<rect x="13" y="13" width="22" height="38" fill="none" stroke="#FFCC00" stroke-width="5"/>' +
        '<text x="43" y="29" ' + f + ' font-size="9" font-weight="700" letter-spacing="0.4" fill="#FFFFFF">NATIONAL</text>' +
        '<text x="43" y="40.5" ' + f + ' font-size="8.4" font-weight="700" letter-spacing="0.2" fill="#FFFFFF">GEOGRAPHIC</text>';
      break;

    case 1:
      bgDefs =
        '<linearGradient id="' + id + 'g" x1="0" y1="0" x2="1" y2="1">' +
        '<stop offset="0%" stop-color="#E60012"/><stop offset="100%" stop-color="#9B000D"/>' +
        '</linearGradient>';
      content =
        '<rect width="112" height="64" fill="url(#' + id + 'g)"/>' +
        '<ellipse cx="56" cy="4" rx="70" ry="28" fill="rgba(255,255,255,0.12)"/>' +
        '<text x="39" y="40.5" text-anchor="middle" ' + f + ' font-size="22" font-weight="900" letter-spacing="0.4" fill="#FFFFFF">TRT</text>' +
        '<rect x="65" y="16" width="1.5" height="32" rx="0.75" fill="rgba(255,255,255,0.45)"/>' +
        '<path d="M73 21 L83 14 H91 V49 H82.5 V24.5 L76 28.5 Z" fill="#FFFFFF"/>';
      break;

    case 2:
      bgDefs =
        '<linearGradient id="' + id + 'g" x1="0" y1="0" x2="1" y2="1">' +
        '<stop offset="0%" stop-color="#123A8C"/><stop offset="100%" stop-color="#06163B"/>' +
        '</linearGradient>';
      content =
        '<rect width="112" height="64" fill="url(#' + id + 'g)"/>' +
        '<polygon points="74,0 112,0 112,28" fill="rgba(56,189,248,0.16)"/>' +
        '<polygon points="0,42 0,64 38,64" fill="rgba(227,30,36,0.22)"/>' +
        '<text x="55" y="40" text-anchor="middle" ' + f + ' font-size="31" font-weight="900" font-style="italic" letter-spacing="-1" fill="#FFFFFF">NTV</text>' +
        '<path d="M21 46 H89 L86 50.5 H18 Z" fill="#E31E24"/>';
      break;

    case 3:
      bgDefs =
        '<linearGradient id="' + id + 'g" x1="0" y1="0" x2="1" y2="1">' +
        '<stop offset="0%" stop-color="#12337D"/><stop offset="100%" stop-color="#051130"/>' +
        '</linearGradient>';
      content =
        '<rect width="112" height="64" fill="url(#' + id + 'g)"/>' +
        '<circle cx="96" cy="54" r="30" fill="rgba(0,174,239,0.14)"/>' +
        star(31, 18, 3.6, '#FFFFFF') +
        star(43, 12.5, 3.6, '#FFFFFF') +
        star(56, 10.5, 3.9, '#FFFFFF') +
        star(69, 12.5, 3.6, '#FFFFFF') +
        star(81, 18, 3.6, '#FFFFFF') +
        '<text x="45.5" y="40" text-anchor="middle" ' + f + ' font-size="11.2" font-weight="900" letter-spacing="0.4" fill="#FFFFFF">EUROSPORT</text>' +
        '<rect x="84" y="26.5" width="17" height="19" rx="4" fill="#00AEEF"/>' +
        '<text x="92.5" y="40.5" text-anchor="middle" ' + f + ' font-size="13" font-weight="900" fill="#FFFFFF">1</text>' +
        '<rect x="12" y="49" width="89" height="2" rx="1" fill="rgba(255,255,255,0.2)"/>';
      break;

    case 4:
      bgDefs =
        '<linearGradient id="' + id + 'g" x1="0" y1="0" x2="0" y2="1">' +
        '<stop offset="0%" stop-color="#0A3A52"/><stop offset="100%" stop-color="#031622"/>' +
        '</linearGradient>' +
        '<radialGradient id="' + id + 'b" cx="50%" cy="20%" r="70%">' +
        '<stop offset="0%" stop-color="#2BB5DC"/><stop offset="100%" stop-color="#06273B"/>' +
        '</radialGradient>';
      content =
        '<rect width="112" height="64" fill="url(#' + id + 'g)"/>' +
        '<circle cx="56" cy="86" r="56" fill="url(#' + id + 'b)" opacity="0.55"/>' +
        '<circle cx="56" cy="86" r="56" fill="none" stroke="rgba(125,211,252,0.48)" stroke-width="1"/>' +
        '<rect x="24" y="14" width="18" height="18" rx="1.5" fill="#FFFFFF"/>' +
        '<rect x="47" y="14" width="18" height="18" rx="1.5" fill="#FFFFFF"/>' +
        '<rect x="70" y="14" width="18" height="18" rx="1.5" fill="#FFFFFF"/>' +
        '<text x="33" y="28" text-anchor="middle" ' + f + ' font-size="13.5" font-weight="900" fill="#072230">B</text>' +
        '<text x="56" y="28" text-anchor="middle" ' + f + ' font-size="13.5" font-weight="900" fill="#072230">B</text>' +
        '<text x="79" y="28" text-anchor="middle" ' + f + ' font-size="13.5" font-weight="900" fill="#072230">C</text>' +
        '<text x="58" y="49" text-anchor="middle" ' + f + ' font-size="12" font-weight="700" letter-spacing="3.8" fill="#FFFFFF">EARTH</text>';
      break;

    case 5:
      bgDefs =
        '<linearGradient id="' + id + 'g" x1="0" y1="0" x2="1" y2="1">' +
        '<stop offset="0%" stop-color="#D9000D"/><stop offset="100%" stop-color="#940008"/>' +
        '</linearGradient>';
      content =
        '<rect width="112" height="64" fill="url(#' + id + 'g)"/>' +
        '<ellipse cx="56" cy="0" rx="68" ry="24" fill="rgba(255,255,255,0.1)"/>' +
        '<text x="56" y="34" text-anchor="middle" ' + f + ' font-size="27" font-weight="900" letter-spacing="1.2" fill="#FFFFFF">CNN</text>' +
        '<text x="56" y="34" text-anchor="middle" ' + f + ' font-size="27" font-weight="900" letter-spacing="1.2" fill="none" stroke="#B30009" stroke-width="1.3">CNN</text>' +
        '<line x1="25" y1="39.5" x2="87" y2="39.5" stroke="rgba(255,255,255,0.45)" stroke-width="1"/>' +
        '<text x="57.5" y="51.5" text-anchor="middle" ' + f + ' font-size="10.5" font-weight="700" letter-spacing="3.2" fill="#FFFFFF">T\u00dcRK</text>';
      break;

    case 6:
      bgDefs =
        '<linearGradient id="' + id + 'g" x1="0" y1="0" x2="1" y2="1">' +
        '<stop offset="0%" stop-color="#103666"/><stop offset="100%" stop-color="#07152E"/>' +
        '</linearGradient>' +
        '<radialGradient id="' + id + 'b" cx="35%" cy="30%" r="70%">' +
        '<stop offset="0%" stop-color="#FFE066"/><stop offset="45%" stop-color="#F58220"/>' +
        '<stop offset="78%" stop-color="#00A8E8"/><stop offset="100%" stop-color="#0B4680"/>' +
        '</radialGradient>';
      content =
        '<rect width="112" height="64" fill="url(#' + id + 'g)"/>' +
        '<circle cx="22" cy="31" r="14" fill="url(#' + id + 'b)"/>' +
        '<ellipse cx="22" cy="31" rx="14" ry="5.5" transform="rotate(-22 22 31)" fill="none" stroke="rgba(255,255,255,0.38)" stroke-width="1"/>' +
        '<text x="64" y="37" text-anchor="middle" ' + f + ' font-size="16.5" font-weight="800" letter-spacing="-0.4" fill="#FFFFFF" stroke="#081C3B" stroke-width="2.6" paint-order="stroke">Discovery</text>' +
        '<text x="65.5" y="48.5" text-anchor="middle" ' + f + ' font-size="6.8" font-weight="700" letter-spacing="2.4" fill="#A5DCFF">CHANNEL</text>';
      break;

    case 7:
      bgDefs =
        '<linearGradient id="' + id + 'g" x1="0" y1="0" x2="1" y2="1">' +
        '<stop offset="0%" stop-color="#E6007E"/><stop offset="55%" stop-color="#7A00A3"/><stop offset="100%" stop-color="#350066"/>' +
        '</linearGradient>';
      content =
        '<rect width="112" height="64" fill="url(#' + id + 'g)"/>' +
        '<circle cx="70" cy="32" r="28" fill="rgba(255,255,255,0.12)"/>' +
        '<text x="41" y="41" text-anchor="middle" ' + f + ' font-size="22" font-weight="700" letter-spacing="-0.8" fill="#FFFFFF">tv</text>' +
        '<circle cx="69" cy="23.5" r="8" fill="none" stroke="#FFFFFF" stroke-width="5"/>' +
        '<circle cx="69" cy="39.5" r="9.8" fill="none" stroke="#FFFFFF" stroke-width="5.4"/>';
      break;

    case 8:
      bgDefs =
        '<linearGradient id="' + id + 'g" x1="0" y1="0" x2="1" y2="1">' +
        '<stop offset="0%" stop-color="#4A0D5C"/><stop offset="55%" stop-color="#9A165B"/><stop offset="100%" stop-color="#D62D5F"/>' +
        '</linearGradient>' +
        '<linearGradient id="' + id + 'b" x1="0" y1="1" x2="0" y2="0">' +
        '<stop offset="0%" stop-color="#FF6B8A"/><stop offset="100%" stop-color="#FFD166"/>' +
        '</linearGradient>';
      content =
        '<rect width="112" height="64" fill="url(#' + id + 'g)"/>' +
        '<text x="20" y="30" ' + f + ' font-size="16" font-weight="900" letter-spacing="0.4" fill="#FFFFFF">TRT</text>' +
        '<rect x="61" y="21" width="4" height="9" rx="2" fill="url(#' + id + 'b)"/>' +
        '<rect x="68" y="13" width="4" height="17" rx="2" fill="url(#' + id + 'b)"/>' +
        '<rect x="75" y="9" width="4" height="21" rx="2" fill="url(#' + id + 'b)"/>' +
        '<rect x="82" y="16" width="4" height="14" rx="2" fill="url(#' + id + 'b)"/>' +
        '<rect x="89" y="22" width="4" height="8" rx="2" fill="url(#' + id + 'b)"/>' +
        '<line x1="19" y1="35.5" x2="93" y2="35.5" stroke="rgba(255,255,255,0.32)" stroke-width="1"/>' +
        '<text x="57.5" y="50" text-anchor="middle" ' + f + ' font-size="12.5" font-weight="700" letter-spacing="2.8" fill="#FFFFFF">M\u00dcZ\u0130K</text>';
      break;

    case 9:
      bgDefs =
        '<linearGradient id="' + id + 'g" x1="0" y1="0" x2="1" y2="1">' +
        '<stop offset="0%" stop-color="#6B18B0"/><stop offset="100%" stop-color="#2B054D"/>' +
        '</linearGradient>';
      content =
        '<rect width="112" height="64" fill="url(#' + id + 'g)"/>' +
        '<polygon points="0,0 52,0 18,64 0,64" fill="rgba(255,255,255,0.06)"/>' +
        '<text x="56" y="33" text-anchor="middle" ' + f + ' font-size="24" font-weight="900" letter-spacing="-0.6" fill="#FFFFFF">beIN</text>' +
        '<rect x="23" y="39" width="66" height="14" rx="7" fill="#FFFFFF"/>' +
        '<text x="57" y="49.5" text-anchor="middle" ' + f + ' font-size="8.8" font-weight="900" letter-spacing="1.8" fill="#4E0D8A">SPORTS</text>';
      break;

    case 10:
      bgDefs =
        '<linearGradient id="' + id + 'g" x1="0" y1="0" x2="1" y2="1">' +
        '<stop offset="0%" stop-color="#00B4F0"/><stop offset="100%" stop-color="#004DA8"/>' +
        '</linearGradient>';
      content =
        '<rect width="112" height="64" fill="url(#' + id + 'g)"/>' +
        '<circle cx="81" cy="32" r="24" fill="rgba(255,255,255,0.12)"/>' +
        '<text x="13" y="37" ' + f + ' font-size="13.5" font-weight="900" letter-spacing="0.2" fill="#FFFFFF">KANAL</text>' +
        '<circle cx="82" cy="32" r="17.5" fill="none" stroke="rgba(255,255,255,0.85)" stroke-width="2.4"/>' +
        '<path d="M74 21 H81.5 C88 21 92 25.5 92 32 C92 38.5 88 43 81.5 43 H74 Z M79.2 26 V38 H81.4 C85 38 86.8 35.6 86.8 32 C86.8 28.4 85 26 81.4 26 Z" fill="#FFFFFF" fill-rule="evenodd"/>';
      break;

    case 11:
      bgDefs =
        '<linearGradient id="' + id + 'g" x1="0" y1="0" x2="1" y2="1">' +
        '<stop offset="0%" stop-color="#1A2C6B"/><stop offset="100%" stop-color="#091233"/>' +
        '</linearGradient>';
      content =
        '<rect width="112" height="64" fill="url(#' + id + 'g)"/>' +
        '<circle cx="33" cy="32" r="24" fill="rgba(230,0,126,0.14)"/>' +
        '<path d="M33,32 L29.4,27.0 L33,16.5 L36.6,27.0 Z" fill="#E5242A"/>' +
        '<path d="M33,32 L36.6,27.0 L47.7,27.2 L38.9,33.9 Z" fill="#F39200"/>' +
        '<path d="M33,32 L38.9,33.9 L42.1,44.5 L33,38.2 Z" fill="#E6007E"/>' +
        '<path d="M33,32 L33,38.2 L23.9,44.5 L27.1,33.9 Z" fill="#662483"/>' +
        '<path d="M33,32 L27.1,33.9 L18.3,27.2 L29.4,27.0 Z" fill="#009FE3"/>' +
        '<circle cx="33" cy="32" r="1.4" fill="rgba(255,255,255,0.5)"/>' +
        '<text x="53" y="38" ' + f + ' font-size="22" font-weight="900" letter-spacing="-0.6" fill="#FFFFFF">star</text>' +
        '<text x="88" y="47.5" text-anchor="middle" ' + f + ' font-size="7.5" font-weight="700" letter-spacing="1.2" fill="#CBD5E1">TV</text>';
      break;

    default:
      bgDefs =
        '<linearGradient id="' + id + 'g" x1="0" y1="0" x2="1" y2="1">' +
        '<stop offset="0%" stop-color="#334155"/><stop offset="100%" stop-color="#0F172A"/>' +
        '</linearGradient>';
      content =
        '<rect width="112" height="64" fill="url(#' + id + 'g)"/>' +
        '<text x="56" y="37" text-anchor="middle" ' + f + ' font-size="13" font-weight="700" fill="#FFFFFF">' + safeName.slice(0, 12) + '</text>';
  }

  return wrap(bgDefs, content);
}
