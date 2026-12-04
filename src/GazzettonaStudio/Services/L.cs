namespace GazzettonaStudio.Services;

/// <summary>Строки интерфейса на русском и итальянском. Язык выбирается при запуске.</summary>
public static class L
{
    public static string Language { get; set; } = "ru";
    private static string T(string ru, string it) => Language == "it" ? it : ru;

    // Навигация
    public static string Archive => T("Архив", "Archivio");
    public static string Settings => T("Настройки", "Impostazioni");

    // Архив
    public static string ArchiveTitle => T("Архив выпусков", "Archivio dei numeri");
    public static string NewIssue => T("Новый выпуск", "Nuovo numero");
    public static string DuplicateAsBase => T("Дублировать как основу", "Duplica come base");
    public static string Open => T("Открыть", "Apri");
    public static string OpenFolder => T("Открыть папку", "Apri cartella");
    public static string EmptyArchive => T("Пока нет ни одного выпуска. Нажмите «Новый выпуск».", "Ancora nessun numero. Premi «Nuovo numero».");
    public static string IssueN => T("Выпуск №", "Numero");
    public static string PagesShort => T("стр.", "pag.");

    // Редактор
    public static string Back => T("Назад", "Indietro");
    public static string Saved => T("Сохранено", "Salvato");
    public static string Saving => T("Сохраняю…", "Salvataggio…");
    public static string Theme => T("Тема", "Tema");
    public static string Masthead => T("Шапка", "Testata");
    public static string Warnings => T("Замечания", "Avvisi");
    public static string NoWarnings => T("Замечаний нет", "Nessun avviso");
    public static string Overflow => T("текст не влезает в блок", "il testo non entra nel blocco");
    public static string EmptyBlock => T("пустой блок", "blocco vuoto");
    public static string Print => T("Печать", "Stampa");
    public static string Export => T("Экспорт", "Esporta");
    public static string TranslateAll => T("Перевести весь выпуск", "Traduci tutto il numero");
    public static string Pages => T("Страницы", "Pagine");
    public static string AddPage => T("Страница", "Pagina");
    public static string AddRubric => T("Рубрика", "Rubrica");
    public static string PageTheme => T("Тема страницы", "Tema della pagina");
    public static string AsIssue => T("Как у выпуска", "Come il numero");
    public static string DeletePage => T("Удалить страницу", "Elimina pagina");
    public static string Block => T("Блок", "Blocco");
    public static string NoBlock => T("Щёлкните по материалу на странице, чтобы выбрать его.", "Clicca su un articolo nella pagina per selezionarlo.");
    public static string MoveUp => T("Выше", "Su");
    public static string MoveDown => T("Ниже", "Giù");
    public static string PrevPage => T("На пред. стр.", "Pag. prec.");
    public static string NextPage => T("На след. стр.", "Pag. succ.");
    public static string Width => T("Ширина", "Larghezza");
    public static string Columns => T("кол.", "col.");
    public static string Photo => T("Фото…", "Foto…");
    public static string RemovePhoto => T("Убрать фото", "Togli foto");
    public static string DeleteBlock => T("Удалить блок", "Elimina blocco");
    public static string Ai => T("ИИ", "IA");
    public static string Topic => T("О чём написать?", "Di cosa scrivere?");
    public static string Write => T("Написать", "Scrivi");
    public static string Shorten => T("Сократить", "Accorcia");
    public static string NewHeadline => T("Новый заголовок", "Nuovo titolo");
    public static string TranslateTo => T("Перевести →", "Traduci →");
    public static string ChatPlaceholder => T("Попроси что-нибудь про этот блок: «сделай смешнее»…", "Chiedi qualcosa sul blocco: «più divertente»…");
    public static string Send => T("Отправить", "Invia");
    public static string NoKey => T("Добавьте API-ключ Polza в настройках.", "Aggiungi la chiave API di Polza nelle impostazioni.");
    public static string Working => T("ИИ работает…", "L'IA sta lavorando…");
    public static string Exporting => T("Экспорт…", "Esportazione…");
    public static string ExportDone => T("Готово: PDF и PNG в папке export.", "Fatto: PDF e PNG nella cartella export.");
    public static string Done => T("Готово", "Fatto");
    public static string Error => T("Ошибка", "Errore");
    public static string Close => T("Закрыть", "Chiudi");
    public static string Cancel => T("Отмена", "Annulla");
    public static string ConfirmDeleteBlock => T("Удалить этот блок из выпуска?", "Eliminare questo blocco dal numero?");
    public static string ConfirmDeletePage => T("Удалить страницу вместе с её блоками?", "Eliminare la pagina con i suoi blocchi?");
    public static string ConfirmTranslateAll => T("Перевести все материалы на другой язык? Текущий текст во второй версии будет заменён.", "Tradurre tutti gli articoli nell'altra lingua? Il testo attuale dell'altra versione sarà sostituito.");
    public static string Yes => T("Да", "Sì");
    public static string You => T("Вы", "Tu");

    // Настройки
    public static string ApiKey => T("API-ключ Polza", "Chiave API Polza");
    public static string ApiKeyHint => T("Хранится зашифрованным для вашей учётной записи Windows", "Salvata cifrata per il tuo account Windows");
    public static string SaveKey => T("Сохранить", "Salva");
    public static string Check => T("Проверить", "Verifica");
    public static string KeySaved => T("Ключ сохранён", "Chiave salvata");
    public static string KeyOk => T("Ключ работает. Доступно моделей: ", "La chiave funziona. Modelli disponibili: ");
    public static string TextModel => T("Модель для текстов", "Modello per i testi");
    public static string TextModelHint => T("Статьи, перевод IT ↔ RU, заголовки. Нажмите «Проверить», чтобы загрузить список.", "Articoli, traduzione IT ↔ RU, titoli. Premi «Verifica» per caricare l'elenco.");
    public static string IssuesFolder => T("Папка с выпусками", "Cartella dei numeri");
    public static string Change => T("Изменить…", "Cambia…");
    public static string UiLanguage => T("Язык интерфейса", "Lingua dell'interfaccia");
    public static string RestartHint => T("Язык интерфейса сменится после перезапуска.", "La lingua cambierà al prossimo avvio.");
}
