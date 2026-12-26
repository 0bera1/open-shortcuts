using System.Collections.Generic;
using System.Linq;

namespace OpenShortcut.Models;

public static class ActionCatalog
{
    public static IReadOnlyList<ShortcutAction> All { get; } =
    [
        new(ActionId.DefaultBrowser, "Varsayılan Tarayıcı", "Tarayıcı", ["Varsayılan", "Tarayıcı"], "Globe", "Varsayılan web tarayıcını açar"),
        new(ActionId.Terminal, "Terminal", "Terminal", ["Terminal"], "WindowConsole", "Windows Terminal'de yeni bir sekme açar"),
        new(ActionId.ThisPc, "Bu Bilgisayar", "Bu Bilgisayar", ["Bu Bilgisayar"], "Desktop", "Dosya Gezgini'nde Bu Bilgisayar'ı açar"),
        new(ActionId.TaskManager, "Görev Yöneticisi", "Görev Yöneticisi", ["Görev", "Yöneticisi"], "DesktopPulse", "Görev Yöneticisi'ni açar"),
        new(ActionId.FileExplorer, "Dosya Gezgini", "Dosya Gezgini", ["Dosya", "Gezgini"], "Folder", "Dosya Gezgini'ni açar"),
        new(ActionId.Calculator, "Hesap Makinesi", "Hesap Makinesi", ["Hesap", "Makinesi"], "Calculator", "Hesap Makinesi'ni açar"),
        new(ActionId.Notepad, "Not Defteri", "Not Defteri", ["Not", "Defteri"], "Notepad", "Not Defteri'ni açar"),
        new(ActionId.CommandPrompt, "Komut İstemi", "Komut İstemi", ["Komut", "İstemi"], "Prompt", "Komut İstemi'ni açar"),
        new(ActionId.PowerShell, "PowerShell", "PowerShell", ["PowerShell"], "Code", "Windows PowerShell'i açar"),
        new(ActionId.Paint, "Paint", "Paint", ["Paint"], "PaintBrush", "Paint'i açar"),
        new(ActionId.Settings, "Ayarlar", "Ayarlar", ["Ayarlar"], "Settings", "Windows Ayarları'nı açar"),
        new(ActionId.ControlPanel, "Denetim Masası", "Denetim Masası", ["Denetim", "Masası"], "Options", "Denetim Masası'nı açar"),
        new(ActionId.Screenshot, "Ekran Alıntısı", "Ekran Alıntısı", ["Ekran", "Alıntısı"], "Screenshot", "Ekran alıntısı aracını başlatır"),
        new(ActionId.RecycleBin, "Geri Dönüşüm Kutusu", "Geri Dönüşüm", ["Geri Dönüşüm", "Kutusu"], "BinRecycle", "Geri Dönüşüm Kutusu'nu açar"),
        new(ActionId.Downloads, "İndirilenler", "İndirilenler", ["İndirilenler"], "ArrowDownload", "İndirilenler klasörünü açar"),
        new(ActionId.Documents, "Belgeler", "Belgeler", ["Belgeler"], "DocumentText", "Belgeler klasörünü açar")
    ];

    private static readonly Dictionary<ActionId, ShortcutAction> ById = All.ToDictionary(action => action.Id);

    public static ShortcutAction Get(ActionId id) =>
        ById.TryGetValue(id, out ShortcutAction? action) ? action : ById[ActionId.DefaultBrowser];
}
