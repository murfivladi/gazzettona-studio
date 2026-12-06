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

    // Версия 2: голос
    public static string Dictate => T("Надиктовать (RU или IT)", "Detta (RU o IT)");
    public static string MicError => T("Не удалось включить микрофон. Проверьте: Параметры → Конфиденциальность → Микрофон → «Разрешить классическим приложениям»", "Impossibile usare il microfono. Controlla: Impostazioni → Privacy → Microfono → «Consenti alle app desktop»");

    // Мастер
    public static string Wizard => T("Мастер", "Procedura guidata");
    public static string EmptyIssue => T("Пустой выпуск", "Numero vuoto");
    public static string WizardIdea => T("О чём будет этот выпуск?", "Di cosa parlerà questo numero?");
    public static string WizardIdeaHint => T("Пара слов: события, люди, повод. Можно надиктовать.", "Qualche parola: eventi, persone, occasione. Puoi dettare.");
    public static string Start => T("Начать", "Inizia");
    public static string PreparingQuestions => T("ИИ готовит вопросы под этот выпуск…", "L'IA prepara le domande per questo numero…");
    public static string QuestionOf => T("Вопрос {0} из {1}", "Domanda {0} di {1}");
    public static string OwnAnswer => T("Или ответь своими словами", "Oppure rispondi con parole tue");
    public static string AttachPhoto => T("Приложить фото", "Allega foto");
    public static string PhotosAttached => T("Фото: ", "Foto: ");
    public static string Next => T("Дальше", "Avanti");
    public static string EnoughQuestions => T("Хватит вопросов — собрать", "Basta domande — componi");
    public static string BuildTitle => T("Собираем выпуск", "Componiamo il numero");
    public static string AiDecides => T("Пусть решит ИИ", "Decide l'IA");
    public static string GenerateImages => T("Сгенерировать картинки к материалам", "Genera le immagini per gli articoli");
    public static string TranslateSecond => T("Сразу перевести на второй язык", "Traduci subito nell'altra lingua");
    public static string BuildIssue => T("Собрать выпуск", "Componi il numero");
    public static string StepPlan => T("ИИ пишет материалы…", "L'IA scrive gli articoli…");
    public static string StepTranslate => T("Перевод", "Traduzione");
    public static string StepImages => T("Картинка", "Immagine");
    public static string IssueLanguage => T("Язык выпуска для текстов", "Lingua dei testi");

    // Картинки
    public static string AiImage => T("Картинка ИИ", "Immagine IA");
    public static string ImagePromptPlaceholder => T("Что нарисовать (лучше по-английски)", "Cosa disegnare (meglio in inglese)");
    public static string SuggestPrompt => T("Придумать описание", "Suggerisci descrizione");
    public static string GenerateImage => T("Сгенерировать", "Genera");
    public static string GeneratingImage => T("Рисую картинку… это может занять до минуты", "Disegno l'immagine… può volerci un minuto");

    // Погода и расходы
    public static string RefreshWeather => T("Обновить погоду", "Aggiorna meteo");
    public static string WeatherFromForecast => T("Погода из прогноза", "Meteo dalle previsioni");
    public static string WeatherUnavailable => T("Прогноз для этой даты недоступен (Open-Meteo даёт его примерно на 2 недели вперёд).", "Previsioni non disponibili per questa data (Open-Meteo copre circa 2 settimane).");
    public static string Spent => T("Расход", "Spesa");
    public static string Limit => T("лимит", "limite");
    public static string LimitExceeded => T("Расход на этот выпуск превысил лимит из настроек. Генерация не остановлена.", "La spesa per questo numero ha superato il limite. La generazione non è bloccata.");
    public static string Balance => T("Баланс Polza", "Saldo Polza");

    // Экспорт
    public static string ThemeEditor => T("Редактор тем", "Editor dei temi");
    public static string ThemeEditorHint => T("Свои темы: цвета, шрифты, размеры. Правки видны на полосе сразу и сохраняются в библиотеку — тема доступна во всех выпусках.", "Temi personali: colori, font, dimensioni. Le modifiche si vedono subito e finiscono in libreria, disponibili in tutti i numeri.");
    public static string MyThemes => T("Мои темы", "I miei temi");
    public static string NewTheme => T("Новая", "Nuovo");
    public static string Duplicate => T("Копия", "Copia");
    public static string ApplyToIssue => T("На весь выпуск", "A tutto il numero");
    public static string ApplyToPage => T("На страницу", "Alla pagina");
    public static string ThemeName => T("Название", "Nome");
    public static string ThemeBase => T("Основа (линейки и характер)", "Base (filetti e carattere)");
    public static string Colors => T("Цвета", "Colori");
    public static string ColorPaper => T("Бумага", "Carta");
    public static string ColorInk => T("Текст", "Testo");
    public static string ColorAccent => T("Акцент", "Accento");
    public static string ColorHighlight => T("Плашка", "Fascetta");
    public static string KickerPlate => T("Плашка под рубрикой", "Fascetta sotto la rubrica");
    public static string FontsSection => T("Шрифты", "Font");
    public static string LatinOnly => T("только латиница", "solo latino");
    public static string FontHead => T("Заголовки", "Titoli");
    public static string FontBody => T("Текст", "Testo");
    public static string FontKicker => T("Рубрики", "Rubriche");
    public static string FontMasthead => T("Название в шапке", "Testata");
    public static string AsMasthead => T("Как в шапке", "Come la testata");
    public static string HeadWeight => T("Жирность заголовков", "Peso dei titoli");
    public static string WeightRegular => T("Обычный", "Normale");
    public static string WeightBold => T("Жирный", "Grassetto");
    public static string WeightBlack => T("Очень жирный", "Nero");
    public static string Italic => T("Курсив", "Corsivo");
    public static string Uppercase => T("Капсом", "Maiuscolo");
    public static string HeadSize => T("Размер заголовков, %", "Dimensione titoli, %");
    public static string BodySize => T("Размер текста, %", "Dimensione testo, %");
    public static string Rules => T("Линейки", "Filetti");
    public static string RuleDouble => T("Двойные", "Doppi");
    public static string RuleSolid => T("Тонкие цветные", "Sottili colorati");
    public static string RuleThick => T("Толстые", "Spessi");
    public static string RuleNone => T("Без линеек", "Nessuno");
    public static string LeadAlign => T("Главный заголовок", "Titolo principale");
    public static string AlignLeft => T("Слева", "A sinistra");
    public static string AlignCenter => T("По центру", "Al centro");
    public static string DeleteTheme => T("Удалить тему из библиотеки", "Elimina il tema dalla libreria");
    public static string ConfirmDeleteTheme => T("Удалить тему из библиотеки? В выпусках, где она уже стоит, она останется.", "Eliminare il tema dalla libreria? Resterà nei numeri dove è già usato.");
    public static string ThemeNotUsed => T("В этом выпуске тема пока не стоит.", "Tema non ancora usato in questo numero.");
    public static string ThemeUsedOn => T("Стоит на страницах:", "Usato alle pagine:");
    public static string FreeCanvas => T("Свободный холст", "Tela libera");
    public static string FreeCanvasHint => T("Блоки страницы можно таскать за верхнюю полоску и тянуть за уголок; стрелки сдвигают на 1 мм (Shift — 5 мм), Alt отключает привязку к сетке.", "Trascina i blocchi dalla barra in alto e ridimensionali dall'angolo; le frecce spostano di 1 mm (Shift — 5 mm), Alt disattiva l'aggancio.");
    public static string BringFront => T("Вперёд", "Avanti");
    public static string SendBack => T("Назад", "Indietro");
    public static string Rotation => T("Поворот, °", "Rotazione, °");
    public static string Agent => T("ИИ-агент", "Agente IA");
    public static string AgentHint => T("Попросите что угодно: переписать статью, добавить полосу, сменить тему, сгенерировать картинку, сделать кроссворд, экспортировать. Агент сам вызывает инструменты редактора; любое действие можно откатить через историю.", "Chiedi qualsiasi cosa: riscrivere un articolo, aggiungere una pagina, cambiare tema, generare un'immagine, fare un cruciverba, esportare. L'agente usa da solo gli strumenti dell'editor; ogni azione si annulla dalla cronologia.");
    public static string AgentPlaceholder => T("Например: сделай полосу про Этну с картинкой и сократи передовицу", "Es.: fai una pagina sull'Etna con immagine e accorcia l'editoriale");
    public static string NewConversation => T("Новый разговор", "Nuova conversazione");
    public static string Stop => T("Стоп", "Stop");
    public static string AgentWorking => T("Агент работает…", "L'agente lavora…");
    public static string AgentStopped => T("Агент остановлен.", "Agente fermato.");
    public static string AgentModelHint => T("Модель должна поддерживать tool calling — выберите такую в настройках (например, GPT-4.1 или Claude).", "Il modello deve supportare il tool calling — sceglilo nelle impostazioni (es. GPT-4.1 o Claude).");
    public static string ExportDoneV2 => T("Готово: PDF для печати, чёрно-белый PDF для домашнего принтера, лёгкий PDF и PNG в папке export.", "Fatto: PDF per la stampa, PDF in bianco e nero per la stampante di casa, PDF leggero e PNG nella cartella export.");

    // Настройки v2
    public static string ImageModel => T("Модель для картинок", "Modello per le immagini");
    public static string TranscribeModel => T("Распознавание речи", "Riconoscimento vocale");
    public static string IssueLimit => T("Лимит на выпуск, ₽ (0 — без лимита)", "Limite per numero, ₽ (0 — nessuno)");
    public static string IssueLimitHint => T("При превышении приложение предупредит, но не остановит генерацию.", "Oltre il limite l'app avvisa ma non blocca.");

    // Диагностика WebView2
    public static string WebViewMissing => T("Не найден компонент Microsoft Edge WebView2 Runtime, без него полоса не отображается. Установите его: https://go.microsoft.com/fwlink/p/?LinkId=2124703", "Manca Microsoft Edge WebView2 Runtime, senza il quale la pagina non si vede. Installalo: https://go.microsoft.com/fwlink/p/?LinkId=2124703");
    public static string WebViewTimeout => T("Встроенный браузер WebView2 не запустился ни в обычном, ни в безопасном режиме. Попробуйте перезагрузить компьютер; если не поможет — добавьте папку программы в исключения антивируса.", "Il browser integrato WebView2 non si è avviato né in modalità normale né sicura. Riavvia il computer; se non basta, aggiungi la cartella del programma alle eccezioni dell'antivirus.");
    public static string WebViewCrashed => T("Встроенный браузер WebView2 упал. Вернитесь в архив и откройте выпуск снова.", "Il browser integrato WebView2 si è chiuso. Torna all'archivio e riapri il numero.");
    public static string SeeLog => T("Подробности в журнале:", "Dettagli nel registro:");
    public static string PageNotReady => T("Полоса не загрузилась за 15 секунд.", "La pagina non si è caricata in 15 secondi.");
    public static string OpenLog => T("Открыть журнал", "Apri registro");
    public static string WebViewStarting => T("Запускаю встроенный браузер…", "Avvio del browser integrato…");
    public static string WebViewSafeMode => T("Пробую запустить браузер без ускорения видеокартой…", "Provo ad avviare il browser senza accelerazione grafica…");

    // Обновления
    public static string Version => T("Версия", "Versione");
    public static string CheckUpdates => T("Проверить обновления", "Cerca aggiornamenti");
    public static string UpdateAvailable => T("Доступна новая версия", "Nuova versione disponibile");
    public static string UpdateNow => T("Обновить и перезапустить", "Aggiorna e riavvia");
    public static string Downloading => T("Скачиваю", "Scarico");
    public static string Checking => T("Проверяю…", "Controllo…");
    public static string UpToDate => T("У вас последняя версия.", "Hai l'ultima versione.");
    public static string PortableNoUpdates => T("Это копия из zip-архива — она не обновляется сама. Установите программу через GazzettonaStudio-win-Setup.exe из релизов на GitHub.", "Questa è una copia dallo zip e non si aggiorna da sola. Installa il programma con GazzettonaStudio-win-Setup.exe dalle release su GitHub.");

    // Версия 3: персонажи, память, игры
    public static string Personas => T("Персонажи", "Personaggi");
    public static string PersonasHint => T("Друзья, семья, коты — ИИ будет писать о них в тему, а гороскоп сделает персональным.", "Amici, famiglia, gatti — l'IA scriverà di loro e farà l'oroscopo personale.");
    public static string AddPersona => T("Добавить персонажа", "Aggiungi personaggio");
    public static string PersonaName => T("Имя", "Nome");
    public static string PersonaRole => T("Кто это (мама, кот, сосед…)", "Chi è (mamma, gatto, vicino…)");
    public static string PersonaBirthday => T("День рождения (дд.мм)", "Compleanno (gg.mm)");
    public static string PersonaDescription => T("Характер, привычки, любимые шутки", "Carattere, abitudini, battute preferite");
    public static string DeletePersona => T("Удалить персонажа", "Elimina personaggio");
    public static string ConfirmDeletePersona => T("Удалить этого персонажа?", "Eliminare questo personaggio?");
    public static string NoPersona => T("Выберите персонажа слева или добавьте нового.", "Scegli un personaggio a sinistra o aggiungine uno.");
    public static string Memory => T("Память редакции", "Memoria della redazione");
    public static string MemoryHint => T("ИИ учитывает это во всех текстах и в мастере.", "L'IA ne tiene conto in tutti i testi e nella procedura guidata.");
    public static string RunningJokes => T("Сквозные шутки и сюжеты (по одной на строку)", "Battute e storie ricorrenti (una per riga)");
    public static string PastIssues => T("Прошлые выпуски", "Numeri passati");
    public static string UpdateMemory => T("Обновить память по всем выпускам", "Aggiorna la memoria da tutti i numeri");
    public static string Save => T("Сохранить", "Salva");
    public static string NoSummaries => T("Пока пусто. Пересказы появляются после экспорта выпуска или по кнопке выше.", "Ancora vuoto. I riassunti compaiono dopo l'esportazione o con il pulsante sopra.");
    public static string Crossword => T("Кроссворд (ИИ)", "Cruciverba (IA)");
    public static string Sudoku => T("Судоку", "Sudoku");
    public static string RemoveGame => T("Убрать игру", "Togli gioco");
    public static string CrosswordHint => T("Тема кроссворда берётся из поля «О чём написать?» (можно оставить пустым).", "Il tema del cruciverba viene dal campo «Di cosa scrivere?» (può restare vuoto).");
    public static string HoroscopeSigns => T("Гороскоп по знакам", "Oroscopo per segni");
    public static string HoroscopeFamily => T("Гороскоп для своих", "Oroscopo per i nostri");
    public static string NoPersonasForHoroscope => T("Сначала добавьте персонажей в разделе «Персонажи».", "Prima aggiungi i personaggi nella sezione «Personaggi».");

    // Трей, заметки, история
    public static string TrayOpen => T("Открыть Gazzettona Studio", "Apri Gazzettona Studio");
    public static string QuickNote => T("Быстрая заметка", "Nota veloce");
    public static string TrayExit => T("Выход", "Esci");
    public static string QuickNoteTitle => T("Идея для следующего выпуска", "Idea per il prossimo numero");
    public static string QuickNotePlaceholder => T("Что случилось, что смешного, о ком написать… (Ctrl+Enter — сохранить)", "Cosa è successo, cosa c'è di buffo… (Ctrl+Invio — salva)");
    public static string PendingNotes => T("Заметок к следующему выпуску: {0}", "Note per il prossimo numero: {0}");
    public static string NotesWillBeUsed => T("Мастер учтёт ваши заметки ({0}). Можно добавить что-то ещё.", "La procedura userà le tue note ({0}). Puoi aggiungere altro.");
    public static string QuickNotesHeader => T("Заметки к следующему выпуску", "Note per il prossimo numero");
    public static string QuickNotesEmpty => T("Пока нет. Добавляйте их из трея или горячей клавишей — мастер учтёт их в новом выпуске.", "Ancora nessuna. Aggiungile dal vassoio o con la scorciatoia — la procedura le userà.");
    public static string DeleteNote => T("Удалить заметку", "Elimina nota");
    public static string CloseToTray => T("Крестик сворачивает в трей", "La X riduce nel vassoio");
    public static string HotkeyHint => T("Быстрая заметка из любой программы: {0}. Полный выход — через меню значка в трее.", "Nota veloce da qualsiasi programma: {0}. Per uscire usa il menu dell'icona nel vassoio.");
    public static string HotkeyUnavailable => T("Горячую клавишу занять не удалось — заметку можно добавить через меню значка в трее.", "Scorciatoia non disponibile — aggiungi la nota dal menu dell'icona nel vassoio.");
    public static string History => T("История", "Cronologia");
    public static string HistoryHint => T("Снимки сохраняются каждые 3 минуты и перед удалениями. Щёлкните, чтобы вернуть выпуск к этому моменту.", "Le istantanee si salvano ogni 3 minuti e prima delle eliminazioni. Clicca per tornare a quel momento.");
    public static string NoHistory => T("Снимков пока нет", "Ancora nessuna istantanea");
    public static string Today => T("Сегодня", "Oggi");
    public static string ConfirmRestore => T("Вернуть выпуск к состоянию «{0}»? Текущая версия тоже сохранится в истории.", "Riportare il numero a «{0}»? La versione attuale resta nella cronologia.");
    public static string Restored => T("Выпуск возвращён к «{0}».", "Numero riportato a «{0}».");
    public static string SnapshotBroken => T("Этот снимок не читается.", "Questa istantanea non è leggibile.");
}
