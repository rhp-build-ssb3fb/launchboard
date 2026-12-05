using System.Collections.Generic;

namespace LaunchBoard.Core;

/// <summary>Two-language UI strings. Every key must exist in both languages; the selftest checks it.</summary>
public static class I18n
{
    public static readonly string[] Languages = { "ar", "en" };

    private static readonly Dictionary<string, (string Ar, string En)> Map = new()
    {
        ["app.name"] = ("لانش بورد", "LaunchBoard"),
        ["search.placeholder"] = ("ابحث في الاختصارات... (اكتب أي حرف)", "Search shortcuts... (type any letter)"),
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
        ["clipboard.copied"] = ("تم النسخ", "Copied"),
        ["error.launch"] = ("تعذر التشغيل", "Could not launch"),
        ["scale.reset"] = ("إرجاع الحجم الافتراضي", "Reset size"),
    };

    public static string T(string lang, string key)
    {
        if (!Map.TryGetValue(key, out var v)) return key;
        return lang == "ar" ? v.Ar : v.En;
    }

    /// <summary>Arabic counts need their own forms: zero, one, two, 3-10 and 11 and up.</summary>
    private static readonly Dictionary<string, string[]> ArCounts = new()
    {
        ["items.count"] = new[] { "لا عناصر", "عنصر واحد", "عنصران", "{0} عناصر", "{0} عنصرًا" },
        ["selected"] = new[] { "لا شيء محدد", "محدد واحد", "محددان", "{0} محددين", "{0} محددًا" },
    };

    private static readonly Dictionary<string, string[]> EnCounts = new()
    {
        ["items.count"] = new[] { "no items", "1 item", "2 items", "{0} items", "{0} items" },
        ["selected"] = new[] { "nothing selected", "1 selected", "2 selected", "{0} selected", "{0} selected" },
    };

    public static string Count(string lang, string key, int n)
    {
        var table = lang == "ar" ? ArCounts : EnCounts;
        if (!table.TryGetValue(key, out var forms)) return T(lang, key);
        var m = n % 100;
        var i = n == 0 ? 0 : m == 1 ? 1 : m == 2 ? 2 : (m >= 3 && m <= 10) ? 3 : 4;
        return forms[i].Contains("{0}") ? string.Format(forms[i], n) : forms[i];
    }

    public static bool IsRtl(string lang) => lang == "ar";

    public static IEnumerable<string> Keys => Map.Keys;
}
