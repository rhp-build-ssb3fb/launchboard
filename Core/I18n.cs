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
        ["settings.autohide"] = ("الإخفاء بعد خروج المؤشر (ملي ثانية)", "Hide after the cursor leaves (ms)"),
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

    public static bool IsRtl(string lang) => lang == "ar";

    public static IEnumerable<string> Keys => Map.Keys;
}
