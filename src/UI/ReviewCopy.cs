using System;

namespace KvoStava;

// Translate only presentation. Keep stored results and process identities unchanged.
internal static class ReviewCopy
{
    internal static string Text(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;
        string localized = value switch
        {
            "Pause unused video or 3D tabs. Check downloads, forms and meetings first." =>
                "Спрете видеото или 3D разделите. Проверете изтеглянията, формулярите и срещите.",
            "Check the browser task manager for busy tabs. Save forms and check downloads." =>
                "Проверете натоварените раздели в браузъра. Запазете формулярите и проверете изтеглянията.",
            "Let shaders or asset imports finish. Stop Play mode when your test is done." =>
                "Изчакайте шейдърите или импортирането да приключат. Излезте от режима за игра след теста.",
            "Pause viewport playback or wait for the render to finish." =>
                "Спрете прегледа или изчакайте рендерирането да приключи.",
            "Finish your recording or stream before changing encoder or preview settings." =>
                "Завършете записа или излъчването, преди да променяте кодирането или прегледа.",
            "Let the export finish, or pause timeline playback and previews." =>
                "Изчакайте експортирането или спрете възпроизвеждането и прегледа.",
            "Development process. Check the editor or terminal for builds, tests or a local server." =>
                "Проверете редактора и терминала за компилации, тестове или локален сървър.",
            "Communication app. Check for an active call, screen share or upload before changing it." =>
                "Проверете за активен разговор, споделен екран или качване.",
            "Pause playback when you are done listening or watching." =>
                "Спрете възпроизвеждането, когато приключите.",
            "Inspect the busiest process and manage its work in the owning app." =>
                "Проверете най-натоварения процес и управлявайте работата му от приложението.",
            "Review needs one accessible app window to request a close." =>
                "Необходим е един достъпен прозорец за заявка за затваряне.",
            "The app or load changed. Refresh and review again."
            or "This app or the load changed. Refresh the list." =>
                "Приложението или товарът се промениха. Опреснете списъка.",
            "Cancelled. No request sent." => "Отказано. Не е изпратена заявка.",
            "Windows declined the request. Check for an open dialog." =>
                "Windows отказа заявката. Проверете за отворен диалогов прозорец.",
            "Could not verify or reach the window. Check the app directly." =>
                "Прозорецът не е достъпен. Проверете приложението.",
            "Check the app for a save prompt or open dialog." =>
                "Проверете приложението за подкана за запис или отворен диалог.",
            "Too few recent samples to compare resource use." =>
                "Недостатъчно скорошни измервания за сравнение.",
            "Comparable readings were unavailable." => "Няма сравними измервания.",
            "Measuring system load after the window closed…" =>
                "Измерване след затваряне на прозореца…",
            "Use one executable name per line, without a folder or wildcard." =>
                "Въведете по едно име на ред без папка или заместващ знак.",
            "Could not save your app protection. Check access to the settings folder." =>
                "Грешка при запис на защитата. Проверете достъпа до папката с настройки.",
            "GPU engines and memory can overlap. Check the system readings after reducing work." =>
                "Паметта и GPU блоковете могат да се припокриват. Проверете показанията след намаляване на товара.",
            _ => Desktop.Translate(value),
        };
        if (value.StartsWith("If the app group stops", StringComparison.Ordinal))
            localized = value
                .Replace("If the app group stops", "При спиране на групата")
                .Replace("up to ", "до ")
                .Replace("CPU percentage points", "процентни пункта CPU")
                .Replace(" and ", " и ")
                .Replace("RAM working set", "работна RAM")
                .Replace("One window may free less.", "Един прозорец може да освободи по-малко.");
        if (value.StartsWith("System before → after", StringComparison.Ordinal))
            localized = value
                .Replace("System before → after", "Преди → след")
                .Replace("RAM free", "RAM свободна")
                .Replace(" pp)", " пр. п.)")
                .Replace(
                    "Other work can affect these readings. The app may still be running.",
                    "Другите задачи влияят на измерванията. Приложението може още да работи."
                );
        if (value.EndsWith(" window closed", StringComparison.Ordinal))
            localized = value[..^" window closed".Length] + " · Прозорецът е затворен";
        if (value.StartsWith("Window close unconfirmed for ", StringComparison.Ordinal))
            localized =
                "Затварянето не е потвърдено за " + value["Window close unconfirmed for ".Length..];
        return Desktop.L(value, localized);
    }
}
