// "Onay kutusu işaretli olmalı" (MustBeTrueAttribute) için jQuery Validation adaptörü.
(function ($) {
    if (!$ || !$.validator || !$.validator.unobtrusive) return;

    $.validator.addMethod("mustbetrue", function (value, element) {
        return element.checked;
    });
    $.validator.unobtrusive.adapters.addBool("mustbetrue");
})(window.jQuery);
