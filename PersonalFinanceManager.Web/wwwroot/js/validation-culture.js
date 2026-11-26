// Number checks in the browser that follow the page's language (D-52, D-91).
// jQuery Validation's own "number" and "range" rules only accept a dot as the decimal separator,
// so they would refuse a correct Bulgarian amount like 45,90. These replacements read the
// separator the layout puts on <html data-decimal-separator="…"> and accept that one.
// The server checks again in the same language, so this is only for quick feedback.
(function ($) {
    if (!$ || !$.validator) return;

    var separator = document.documentElement.getAttribute('data-decimal-separator') || '.';

    // "1 234,56" → 1234.56; NaN when it isn't a number in the page's format
    function parse(value) {
        var text = String(value).trim().replace(/[\s  ]/g, '');   // spaces used as thousands separators
        if (separator !== '.') {
            if (text.indexOf('.') !== -1) return NaN;   // a dot is not a decimal point in this language
            text = text.replace(separator, '.');
        }
        return /^-?\d+(\.\d+)?$/.test(text) ? parseFloat(text) : NaN;
    }

    $.validator.methods.number = function (value, element) {
        return this.optional(element) || !isNaN(parse(value));
    };

    $.validator.methods.range = function (value, element, limits) {
        var n = parse(value);
        return this.optional(element) || (!isNaN(n) && n >= limits[0] && n <= limits[1]);
    };
})(window.jQuery);
