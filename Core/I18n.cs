using System.Collections.Generic;

namespace LaunchBoard.Core;

/// <summary>Two-language UI strings. Every key must exist in both languages; the selftest checks it.</summary>
public static class I18n
{
    public static readonly string[] Languages = { "ar", "en" };

    private static readonly Dictionary<string, (string Ar, string En)> Map = new()
    {
        ["app.name"] = ("لانش بورد", "LaunchBoard"),
        ["search.placeholder"] = ("ابحث في كل الصفحات والمجلدات (F3)", "Search every page and folder (F3)"),
        ["search.results"] = ("نتيجة", "results"),
        ["search.none"] = ("لا يوجد نتيجة. جرّب كلمة أقل أو اسم بديل.", "Nothing found. Try fewer letters or an alias."),
        ["search.hint"] = ("Enter للتشغيل، Ctrl+Enter للخصائص، Esc للإغلاق", "Enter launches, Ctrl+Enter opens properties, Esc closes"),
        ["pages"] = ("الصفحات", "Pages"),
        ["page.new"] = ("صفحة جديدة", "New page"),
        ["page.rename"] = ("تغيير اسم الصفحة", "Rename page"),
        ["page.delete"] = ("حذف الصفحة", "Delete page"),
        ["items.count"] = ("عنصر", "items"),
        ["selected"] = ("محدد", "selected"),
        ["scale"] = ("الحجم", "Size"),
        ["undo"] = ("تراجع", "Undo"),
        ["redo"] = ("إعادة", "Redo"),
        ["delete"] = ("حذف", "Delete"),
        ["group.submenu"] = ("تجميع في قائمة فرعية", "Group into submenu"),
        ["rename"] = ("تغيير الاسم", "Rename"),
        ["properties"] = ("الخصائص", "Properties"),
        ["move.to.page"] = ("نقل إلى صفحة", "Move to page"),
        ["move.here"] = ("نقل هنا", "Move here"),
        ["open"] = ("تشغيل", "Open"),
        ["open.location"] = ("فتح مكان الملف", "Open file location"),
        ["add.item"] = ("إضافة عنصر", "Add item"),
        ["add.files"] = ("إضافة ملفات", "Add files"),
        ["settings"] = ("الإعدادات", "Settings"),
        ["settings.language"] = ("اللغة", "Language"),
        ["settings.theme"] = ("المظهر", "Theme"),
        ["settings.hotkey"] = ("اختصار الإظهار", "Show hotkey"),
        ["settings.autohide"] = ("الإخفاء بعد خروج المؤشر، بالمللي ثانية", "Hide after the cursor leaves, in milliseconds"),
        ["settings.corner"] = ("الإظهار عند زاوية الشاشة", "Show at the screen corner"),
        ["settings.desktop"] = ("الإظهار بدبل كليك على سطح المكتب", "Show on desktop double-click"),
        ["settings.startup"] = ("التشغيل مع ويندوز", "Start with Windows"),
        ["settings.backup"] = ("نسخة احتياطية الآن", "Back up now"),
        ["settings.restore"] = ("استرجاع آخر نسخة", "Restore latest backup"),
        ["settings.backup.done"] = ("تم حفظ نسخة", "Backup saved"),
        ["settings.restore.done"] = ("تم الاسترجاع", "Restored"),
        ["theme.dark"] = ("داكن", "Dark"),
        ["theme.light"] = ("فاتح", "Light"),
        ["kind.app"] = ("برنامج", "Program"),
        ["kind.folder"] = ("مجلد", "Folder"),
        ["kind.url"] = ("رابط", "Link"),
        ["kind.doc"] = ("ملف", "File"),
        ["kind.menu"] = ("قائمة فرعية", "Submenu"),
        ["field.name"] = ("الاسم", "Name"),
        ["field.target"] = ("المسار أو الرابط", "Path or URL"),
        ["field.args"] = ("المعاملات", "Arguments"),
        ["field.workdir"] = ("مجلد البدء", "Start in"),
        ["field.alias"] = ("كلمات البحث (اختياري)", "Search words (optional)"),
        ["field.tooltip"] = ("تلميح", "Tooltip"),
        ["field.kind"] = ("النوع", "Kind"),
        ["field.shortcut"] = ("حرف سريع", "Shortcut letter"),
        ["field.admin"] = ("تشغيل كمسؤول", "Run as administrator"),
        ["save"] = ("حفظ", "Save"),
        ["cancel"] = ("إلغاء", "Cancel"),
        ["close"] = ("إغلاق", "Close"),
        ["pin"] = ("تثبيت فوق النوافذ", "Keep on top"),
        ["empty.page"] = ("الصفحة فاضية. اسحب ملفات هنا أو اضغط إضافة عنصر.", "Empty page. Drop files here or use Add item."),
        ["drop.hint"] = ("أفلت الملفات لإضافتها", "Drop files to add them"),
        ["drop.into.folder"] = ("أفلت داخل المجلد", "Drop inside the folder"),
        ["page.add"] = ("صفحة جديدة", "New page"),
        ["folder.new"] = ("مجلد جديد", "New folder"),
        ["folder.default"] = ("افتراضي", "Default"),
        ["folder.window"] = ("نافذة مجلد", "Folder window"),
        ["folder.colour"] = ("لون المجلد", "Folder colour"),
        ["folder.background"] = ("خلفية المجلد", "Folder background"),
        ["folder.font"] = ("الخط", "Font"),
        ["folder.text"] = ("لون النص", "Text colour"),
        ["folder.pinned"] = ("تثبيت المجلد في مكانه", "Pin the folder in place"),
        ["folder.browse"] = ("اختيار…", "Browse…"),
        ["settings.tabs"] = ("شكل التبويبات", "Tabs"),
        ["tabs.wrap"] = ("صفّان", "Two rows"),
        ["tabs.single"] = ("صف واحد", "One row"),
        ["export.settings"] = ("تصدير الإعدادات", "Export settings"),
        ["import.settings"] = ("استيراد الإعدادات", "Import settings"),
        ["export.shortcuts"] = ("تصدير الاختصارات", "Export shortcuts"),
        ["import.shortcuts"] = ("استيراد الاختصارات", "Import shortcuts"),
        ["export.done"] = ("تم التصدير", "Exported"),
        ["import.done"] = ("تم الاستيراد", "Imported"),
        ["export.failed"] = ("لم يتم", "Failed"),
        ["settings.file"] = ("ملف الإعدادات", "Settings file"),
        ["shortcuts.file"] = ("ملف الاختصارات", "Shortcuts file"),
        ["clipboard.copied"] = ("تم النسخ", "Copied"),
        ["error.launch"] = ("تعذر التشغيل", "Could not launch"),
        ["scale.reset"] = ("إرجاع الحجم الافتراضي", "Reset size"),
        ["size.small"] = ("صغير", "Small"),
        ["size.medium"] = ("وسط", "Medium"),
        ["size.large"] = ("كبير", "Large"),
        ["size.tip"] = ("حجم العناصر في هذه الصفحة", "Item size for this page"),
        ["theme.midnight"] = ("أزرق ليلي", "Midnight"),
        ["theme.sand"] = ("رملي", "Sand"),
        ["theme.contrast"] = ("تباين عالٍ", "High contrast"),
        ["kind.special"] = ("أداة", "Tool"),
        ["kind.empty"] = ("فراغ", "Blank"),
        ["field.folder.mode"] = ("طريقة فتح المجلد", "Folder opens as"),
        ["folder.open"] = ("فتح عادي", "Open"),
        ["folder.explorer"] = ("فتح في المستكشف", "Open in Explorer"),
        ["folder.menu"] = ("قائمة بمحتويات المجلد", "Menu of its contents"),
        ["field.special"] = ("الوظيفة", "Action"),
        ["field.focus"] = ("إظهار النافذة المفتوحة بدل فتح نسخة ثانية", "Focus the open window instead of starting a second copy"),
        ["field.window"] = ("حالة النافذة", "Window state"),
        ["win.normal"] = ("عادي", "Normal"),
        ["win.maximized"] = ("مكبرة", "Maximized"),
        ["win.minimized"] = ("مصغرة", "Minimized"),
        ["field.chain"] = ("تشغيل متسلسل، سطر لكل هدف: مسار|تأخير بالمللي ثانية", "Chain launch, one target per line: path|delay in ms"),
        ["special.pin"] = ("تثبيت النافذة", "Pin the window"),
        ["special.options"] = ("الإعدادات", "Options"),
        ["special.exit"] = ("خروج", "Exit"),
        ["special.recent"] = ("الأحدث", "Recent items"),
        ["special.power"] = ("قائمة الطاقة", "Power menu"),
        ["special.desktop"] = ("سطح المكتب", "Desktop"),
        ["special.documents"] = ("المستندات", "Documents"),
        ["special.downloads"] = ("التنزيلات", "Downloads"),
        ["special.pictures"] = ("الصور", "Pictures"),
        ["special.controlpanel"] = ("لوحة التحكم", "Control Panel"),
        ["special.recyclebin"] = ("سلة المحذوفات", "Recycle Bin"),
        ["power.shutdown"] = ("إيقاف التشغيل", "Shut down"),
        ["power.restart"] = ("إعادة التشغيل", "Restart"),
        ["power.signout"] = ("تسجيل الخروج", "Sign out"),
        ["power.sleep"] = ("سكون", "Sleep"),
        ["menu.sort"] = ("ترتيب بالأسماء", "Sort by name"),
        ["menu.duplicate"] = ("نسخ العنصر", "Duplicate item"),
        ["menu.launch.all"] = ("تشغيل كل عناصر الصفحة", "Launch every item in this page"),
        ["menu.insert.empty"] = ("إدراج زر فارغ", "Insert empty button"),
        ["menu.insert.row"] = ("إدراج صف فارغ", "Insert empty row"),
        ["menu.remove.empty"] = ("حذف الأزرار الفارغة", "Remove empty buttons"),
        ["menu.open.menu"] = ("فتح كمحتوى مجلد", "Open as folder menu"),
        ["menu.open.folder"] = ("فتح المجلد", "Open the folder"),
        ["recent.none"] = ("لا يوجد شيء بعد", "Nothing launched yet"),
        ["hotkey.list"] = ("قائمة الاختصارات", "Hotkey list"),
        ["copy"] = ("نسخ", "Copy"),
        ["maint"] = ("الصيانة", "Maintenance"),
        ["maint.relative"] = ("تحويل المسارات إلى نسبية", "Convert paths to relative"),
        ["maint.absolute"] = ("تحويل المسارات إلى مطلقة", "Convert paths to absolute"),
        ["maint.icons"] = ("تحديث الأيقونات", "Refresh icons"),
        ["settings.loop"] = ("تدوير الصفحات عند الطرفين", "Loop page switching at the ends"),
        ["settings.savepin"] = ("حفظ حالة التثبيت بعد الإغلاق", "Keep the pinned state after exit"),
        ["settings.searchtooltip"] = ("البحث داخل التلميحات", "Search tooltip text too"),
        ["settings.closesearch"] = ("إغلاق البحث بعد التشغيل", "Close the search after launching"),
        ["settings.recent"] = ("عدد العناصر في قائمة الأحدث", "Items kept in the recent list"),
        ["done"] = ("تم", "Done"),
        ["nothing.selected"] = ("لا يوجد شيء محدد", "Nothing selected"),
    };

    public static string T(string lang, string key)
    {
        if (!Map.TryGetValue(key, out var v)) return key;
        return lang == "ar" ? v.Ar : v.En;
    }

    /// <summary>
    /// Arabic counts run in five bands, and every count in the interface comes through Count so a page with
    /// 8 items and a page with 12 both read correctly without anyone remembering the rule.
    /// Forms per key, in band order: zero, one, two, 3-10 plural, 11-99 singular accusative, 100 and up singular.
    /// </summary>
    private static readonly Dictionary<string, string[]> ArCounts = new()
    {
        ["items.count"] = new[] { "لا عناصر", "عنصر واحد", "عنصران", "{0} عناصر", "{0} عنصرًا", "{0} عنصر" },
        ["selected"] = new[] { "لا شيء محدد", "محدد واحد", "محددان", "{0} محددين", "{0} محددًا", "{0} محدد" },
        ["drop.added"] = new[] { "لم تُضف عناصر", "أُضيف عنصر واحد", "أُضيف عنصران", "أُضيفت {0} عناصر", "أُضيف {0} عنصرًا", "أُضيف {0} عنصر" },
        ["drop.moved"] = new[] { "لم يُنقل شيء", "نُقل عنصر واحد", "نُقل عنصران", "نُقلت {0} عناصر", "نُقل {0} عنصرًا", "نُقل {0} عنصر" },
        ["drop.copied"] = new[] { "لم يُنسخ شيء", "نُسخ عنصر واحد", "نُسخ عنصران", "نُسخت {0} عناصر", "نُسخ {0} عنصرًا", "نُسخ {0} عنصر" },
    };

    private static readonly Dictionary<string, string[]> EnCounts = new()
    {
        ["items.count"] = new[] { "no items", "1 item", "2 items", "{0} items", "{0} items", "{0} items" },
        ["selected"] = new[] { "nothing selected", "1 selected", "2 selected", "{0} selected", "{0} selected", "{0} selected" },
        ["drop.added"] = new[] { "nothing added", "1 item added", "2 items added", "{0} items added", "{0} items added", "{0} items added" },
        ["drop.moved"] = new[] { "nothing moved", "1 item moved", "2 items moved", "{0} items moved", "{0} items moved", "{0} items moved" },
        ["drop.copied"] = new[] { "nothing copied", "1 item copied", "2 items copied", "{0} items copied", "{0} items copied", "{0} items copied" },
    };

    /// <summary>Which band a count falls in: 0 zero, 1 one, 2 two, 3-10 plural, 11-99 singular accusative, 100 and up singular.</summary>
    public static int CountBand(int n) => n <= 0 ? 0 : n == 1 ? 1 : n == 2 ? 2 : n <= 10 ? 3 : n <= 99 ? 4 : 5;

    public static string Count(string lang, string key, int n)
    {
        var table = lang == "ar" ? ArCounts : EnCounts;
        if (!table.TryGetValue(key, out var forms)) return T(lang, key);
        var form = forms[System.Math.Clamp(CountBand(n), 0, forms.Length - 1)];
        return form.Contains("{0}") ? string.Format(form, n) : form;
    }

    public static bool IsRtl(string lang) => lang == "ar";

    public static IEnumerable<string> Keys => Map.Keys;
}
