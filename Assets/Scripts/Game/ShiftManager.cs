using System.Collections;
using System.Collections.Generic;
using System.Text;
using PostOffice.Controls;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PostOffice.Game
{
    /// <summary>
    /// игра целиком: 3 дня по 5 посылок и 5 клиентов.
    /// утро: приходят посылки (2 из 5 уже со штампами), письмо начальника с правилами дня, обучение (закрыть кивком).
    /// игрок взвешивает и штампует посылки, потом открывает окно. клиенты по очереди просят посылки:
    /// 4 - пришедшие, 1 - ту, которой нет (её можно пересобрать из помятой коробки у мусорки).
    /// на каждого клиента даётся 90 секунд; после пятого клиента смена заканчивается автоматически.
    /// вечер: невыданные заказы утилизируются; лишние посылки, которые никто не заказывал,
    /// просто убираются со склада и не влияют на концовку «Повышение».
    /// после 3-го дня - концовка по штрафам и утилизации заказов.
    /// </summary>
    public class ShiftManager : MonoBehaviour
    {
        [Header("конфигурация")]
        [Tooltip("Ассет с балансом и правилами смены. Если пуст — используются значения полей ниже.")]
        public ShiftConfig config;

        [Header("посылки")]
        [Tooltip("префаб посылки (TapedBox + Parcel), если не заданы размеры ниже")]
        public GameObject parcelPrefab;
        [Tooltip("коробки по размеру: маленькая, средняя, большая. выбираются по содержимому")]
        public GameObject[] parcelPrefabs;
        [Tooltip("витрины с деталями для пересборки (заполняются каждое утро)")]
        public DisplayStock[] displays;
        [Tooltip("куда приходят утренние посылки (склад)")]
        public Transform[] parcelSpawnPoints;
        [Tooltip("все предметы, которые могут быть в посылках (с ItemInfo)")]
        public GameObject[] itemCatalog;
        [Tooltip("куда кладутся помятые коробки с хламом (для пересборки)")]
        public Transform[] spareSpawnPoints;
        public int parcelsPerDay = 5;
        public int prestampedPerDay = 2;
        public int days = 3;

        [Header("окно выдачи")]
        public DropZone windowZone;
        public WindowShutter shutter;
        public PressButton openButton;
        [Tooltip("откуда приходит клиент, где стоит у окна, куда уходит")]
        public Transform customerEntry;
        public Transform customerStand;
        public Transform customerExit;
        public CustomerProfile[] customers;

        [Header("остальное")]
        public CameraNavigator navigator;
        public CameraViewpoint windowViewpoint;
        [Tooltip("Вид рабочего стола, у которого появляется кнопка маркировки")]
        public CameraViewpoint workViewpoint;
        public Mailbox mailbox;

        [System.Serializable]
        public class CustomLetterDay
        {
            [Tooltip("Письма этой смены; можно добавить несколько")]
            public LetterContent[] letters = new LetterContent[0];
        }

        [Header("Пользовательские письма")]
        [Tooltip("Индекс = номер смены - 1. Внутри дня можно добавить несколько писем")]
        public CustomLetterDay[] customLetterDays;
        [Tooltip("Страницы писем по дням; индекс = номер смены - 1")]
        public LetterDefinition[] dayLetters;

        [Tooltip("штампы страны и содержимого появляются со 2-го дня")]
        public StampTool[] stamps;
        [Tooltip("Спрайты штампов на коробках")]
        public StampSpriteLibrary stampSprites;
        public Blackout blackout;
        public MusicManager music;

        [Header("компьютер и оплата")]
        [Tooltip("компьютер: клиенты называют код, данные заказа смотрят в нём. без компьютера (или без света) клиенты описывают посылку сами")]
        public ComputerTerminal computer;
        [Tooltip("экран компьютера в сцене (спрайтовый интерфейс из Assets/Base)")]
        public ComputerScreen computerScreen;
        [Tooltip("стартовый вид на монитор, с которого показывается начальный экран")]
        public CameraViewpoint monitorViewpoint;
        [Tooltip("принтеры наклеек (вечером ненаклеенные убираются)")]
        public StickerPrinter[] printers;
        public PaymentTerminal payment;
        [Tooltip("куда смотрит камера во время оплаты")]
        public CameraViewpoint paymentViewpoint;
        [Tooltip("новая маркировка: 9 ячеек, отдельно от принтера")]
        public MarkingStation marking;
        [Tooltip("корзина с помятыми коробками у мусорки")]
        public ParcelBasket basket;
        [Tooltip("приближение к рабочему столу для меню «Взаимодействовать»")]
        public ClickZoom deskZoom;
        public int basePrice = 150;
        [Tooltip("за каждый начатый килограмм")]
        public int pricePerKg = 100;
        [Tooltip("размер клиентов")]
        public float customerScale = 1f;

        [Header("правила")]
        [Tooltip("насколько вес посылки может отличаться от того, что назвал клиент (кг)")]
        public float requestWeightTolerance = 0.35f;
        [Tooltip("насколько штамп веса может отличаться от настоящего веса (кг)")]
        public float stampWeightTolerance = 0.15f;
        public float maxParcelWeight = 5f;
        [Tooltip("Устарело: отдельного таймера пересборки больше нет, пересборка входит в orderSeconds")]
        [HideInInspector]
        public float repackSeconds = 90f;
        [Tooltip("при стольких штрафах - концовка «Долги»")]
        public int finesForDebts = 5;
        [Tooltip("Время на одного посетителя вместе с его заказом (сек). По заданию - 90 секунд")]
        [UnityEngine.Serialization.FormerlySerializedAs("shiftSeconds")]
        public float orderSeconds = 90f;
        [Tooltip("запустить игру сразу при старте сцены")]
        public bool autoStart = true;

        // ---------- состояние ----------

        public int Day { get; private set; }
        public int Fines { get; private set; }
        public int Utilized { get; private set; }
        /// <summary>посылки, которые никто не заказывал и которые просто лежали на складе (в утилизацию не идут).</summary>
        public int Leftovers { get; private set; }
        public int GoodRepacks { get; private set; }
        public bool AtWorkDesk => navigator != null && workViewpoint != null && navigator.Current == workViewpoint;
        public Country Banned { get; private set; } = Country.None;
        public readonly List<string> FineLog = new List<string>();
        readonly List<string> dayFines = new List<string>();

        enum Detail { None, Country, Contents, Weight, Code }

        class Request
        {
            public Country country;
            public ContentsCategory category;
            public DetailBrand brand;
            public float weight;
            public Parcel parcel;           // null - такой посылки нет (нужна пересборка)
            public List<GameObject> items;  // для несуществующей: что должно быть внутри
            public string code;             // код заказа (называет клиент)
            public int price;               // сумма к оплате
            public bool lookedUp;           // заказ нашли в компьютере
        }

        readonly List<Request> todayRequests = new List<Request>();
        const string CodeChars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        GameUI ui;
        float boxMass = 1f;
        string phaseHint = "";
        int handover;   // сколько раз отдавали посылку текущему клиенту
        Request current;
        Detail currentMissing;
        string currentWho;
        bool orderTimeUp;
        Coroutine orderTimer;
        bool gameStarted;
        bool debtEnding;
        bool debtDialogueStarted;
        bool debtEndingShown;

        /// <summary>клиенты называют коды (компьютер работает).</summary>
        bool CodesActive => computerScreen != null || (computer != null && computer.powered);

        void Start()
        {
            ApplyConfigAndValidate();
            ui = GameUI.Instance != null ? GameUI.Instance : FindAnyObjectByType<GameUI>();
            Parcel.StampLibrary = stampSprites;
            var rb = MiddlePrefab != null ? MiddlePrefab.GetComponent<Rigidbody>() : null;
            if (rb != null) boxMass = rb.mass;

            // спрайтовый компьютер из сцены и новая маркировка
            if (computerScreen != null)
            {
                ComputerScreen.Lookup = LookupOrder;
                computerScreen.startScreenOnLoad = false;
            }
            ComputerUI.Lookup = LookupOrder;
            if (marking != null) marking.Bind(this);
            if (basket != null) basket.shift = this;
            if (mailbox == null) mailbox = FindAnyObjectByType<Mailbox>();
            if (mailbox != null) mailbox.PageRead += OnMailPageRead;

            if (monitorViewpoint == null)
            {
                var monitor = GameObject.Find("Точка: Монитор (старт)");
                if (monitor != null) monitorViewpoint = monitor.GetComponent<CameraViewpoint>();
            }

            // Камера должна стоять у монитора уже в первом кадре, без кадра у окна.
            if (navigator != null && monitorViewpoint != null)
            {
                navigator.startViewpoint = monitorViewpoint;
                navigator.SnapTo(monitorViewpoint);
            }
            if (computerScreen != null && computerScreen.zoom != null)
                computerScreen.zoom.locked = true;

            // Красная кнопка ставней не должна работать на стартовом экране.
            if (openButton != null) openButton.SetInteractable(false);

            // диалог - только у окна/терминала, не в приближении к столу
            GameUI.NearCustomer = () => navigator == null ||
                ((navigator.Current == windowViewpoint || navigator.Current == paymentViewpoint) && ClickZoom.Active == null);

            if (openButton != null) openButton.Pressed += () => { if (shutter != null) shutter.OpenAuto(); };

            PostOfficeProps.Setup();

            // выключатель света слева от компьютера
            var lightSwitch = GameObject.Find("Light_Switch");
            if (lightSwitch != null && lightSwitch.GetComponent<RoomLightSwitch>() == null)
            {
                lightSwitch.AddComponent<RoomLightSwitch>();
                if (lightSwitch.GetComponent<HoverName>() == null)
                    lightSwitch.AddComponent<HoverName>().text = "Выключатель света";
            }

            if (autoStart || computerScreen != null) StartCoroutine(BootGame());
        }

        /// <summary>
        /// Применяет конфиг и чистит данные сцены. Это позволяет запускать игру
        /// даже с пустым/частично заполненным набором данных, не ломая смену.
        /// </summary>
        void ApplyConfigAndValidate()
        {
            if (config != null)
            {
                config.ApplyTo(this);
                if (!config.Validate(out string issue))
                    Debug.LogWarning($"[ShiftManager] ShiftConfig: {issue}. Значения будут ограничены безопасными.");
            }

            days = Mathf.Max(1, days);
            parcelsPerDay = Mathf.Max(1, parcelsPerDay);
            prestampedPerDay = Mathf.Clamp(prestampedPerDay, 0, parcelsPerDay);
            basePrice = Mathf.Max(0, basePrice);
            pricePerKg = Mathf.Max(0, pricePerKg);
            orderSeconds = Mathf.Max(1f, orderSeconds);
            requestWeightTolerance = Mathf.Max(0f, requestWeightTolerance);
            stampWeightTolerance = Mathf.Max(0f, stampWeightTolerance);
            maxParcelWeight = Mathf.Max(0.1f, maxParcelWeight);
            finesForDebts = Mathf.Max(1, finesForDebts);
            customerScale = Mathf.Max(0.01f, customerScale);

            itemCatalog = ContentValidation.SanitizeCatalog(itemCatalog);
            parcelPrefabs = ContentValidation.SanitizeParcelPrefabs(parcelPrefabs);
            if (parcelPrefab != null && (parcelPrefab.GetComponent<Parcel>() == null || parcelPrefab.GetComponent<TapedBox>() == null))
            {
                Debug.LogWarning("[ShiftManager] parcelPrefab не содержит Parcel/TapedBox и будет проигнорирован.");
                parcelPrefab = null;
            }
            parcelSpawnPoints = ContentValidation.Sanitize(parcelSpawnPoints, "parcelSpawnPoints");
            spareSpawnPoints = ContentValidation.Sanitize(spareSpawnPoints, "spareSpawnPoints");
            displays = ContentValidation.Sanitize(displays, "displays");
            customers = ContentValidation.Sanitize(customers, "customers");
            stamps = ContentValidation.Sanitize(stamps, "stamps");
            printers = ContentValidation.Sanitize(printers, "printers");

            if (itemCatalog.Length == 0)
                Debug.LogWarning("[ShiftManager] Каталог предметов пуст: посылки будут без содержимого.");
            if (parcelPrefab == null && parcelPrefabs.Length == 0)
                Debug.LogWarning("[ShiftManager] Не задан ни один префаб посылки: утренние посылки не появятся.");
            if (parcelSpawnPoints.Length == 0)
                Debug.LogWarning("[ShiftManager] Не заданы точки появления посылок: утренние посылки не появятся.");
            if (customers.Length == 0)
                Debug.LogWarning("[ShiftManager] Нет клиентов: смена пройдёт без посетителей.");
        }

        void OnDestroy()
        {
            if (mailbox != null)
            {
                mailbox.PageRead -= OnMailPageRead;
                mailbox.ViewClosed -= OnFirstMailboxClosed;
                mailbox.AllRead -= OnFirstMailboxAllRead;
            }
        }

        void OnFirstMailboxAllRead()
        {
            // Все письма прочитаны — «Назад» снова можно показывать.
            var hudControls = HudControls.Instance;
            if (hudControls != null) hudControls.BackSuppressed = false;
        }

        void OnFirstMailboxClosed()
        {
            if (mailbox != null)
            {
                mailbox.ViewClosed -= OnFirstMailboxClosed;
                mailbox.AllRead -= OnFirstMailboxAllRead;
            }
            var hudControls = HudControls.Instance;
            if (hudControls != null) hudControls.BackSuppressed = false;
            if (navigator != null) navigator.SetHudVisible(true);
        }

        /// <summary>
        /// запуск игры: сначала показываем начальный экран на мониторе (как в прошлой версии),
        /// и только по кнопке «Выйти на смену» начинаем первый день.
        /// </summary>
        IEnumerator BootGame()
        {
            yield return null; // даём ComputerScreen.Start собрать/подключить интерфейс

            // Сначала закрываем экран чёрным; стартовый интерфейс собираем
            // ПОД ним, чтобы после плавного проявления не было резкого скачка.
            var hud = HudControls.Instance;
            if (hud != null) hud.SetBlack(true);

            if (computerScreen != null)
            {
                computerScreen.EnterMonitorInstant();
                if (computerScreen.zoom != null) computerScreen.zoom.locked = true;
            }

            if (hud != null) hud.HudSuppressed = true;
            if (marking != null)
            {
                marking.Close();
                marking.SetHudVisible(false);
            }
            var rui = FindAnyObjectByType<RadioUI>();
            if (rui != null) rui.SetHudVisible(false);
            if (navigator != null) navigator.SetHudVisible(false);

            if (computerScreen != null)
            {
                if (computerScreen.zoom == null || !computerScreen.zoom.IsActive)
                {
                    if (monitorViewpoint == null)
                    {
                        var go = GameObject.Find("Точка: Монитор (старт)");
                        if (go != null) monitorViewpoint = go.GetComponent<CameraViewpoint>();
                    }
                    if (navigator != null && monitorViewpoint != null) navigator.SnapTo(monitorViewpoint);
                }
                computerScreen.ShowStartScreen(BeginShift);
            }
            else BeginShift();

            // Первые 2.4 секунды после запуска — чёрный экран, затем плавное проявление.
            if (hud != null)
            {
                yield return new WaitForSecondsRealtime(2.4f);
                yield return hud.FadeIn(0.9f);
            }
        }

        void BeginShift()
        {
            if (gameStarted) return;
            gameStarted = true;

            // Стартовый экран был в режиме приближения к монитору. После
            // «Выйти на смену» выходим из него и ставим камеру в обычную точку,
            // иначе управление остаётся замороженным.
            if (computerScreen != null && computerScreen.zoom != null)
            {
                computerScreen.zoom.locked = false;
                if (computerScreen.zoom.IsActive) computerScreen.zoom.Exit();
            }

            if (windowViewpoint == null)
            {
                var window = GameObject.Find("Точка: Окно выдачи");
                if (window != null) windowViewpoint = window.GetComponent<CameraViewpoint>();
            }
            var shelving = GameObject.Find("Точка: Стеллаж");
            var shelvingViewpoint = shelving != null ? shelving.GetComponent<CameraViewpoint>() : null;
            var mailboxView = mailbox != null ? mailbox.Viewpoint : null;
            bool startAtMailbox = Day == 0 && mailboxView != null;
            if (navigator != null)
            {
                navigator.freezeView = false;
                // Самый первый выход на смену начинается ровно в той же точке,
                // в которую камера встаёт при обычном клике по почтовому ящику.
                // На 2-й и 3-й смене камера сразу идёт к окну.
                if (startAtMailbox)
                {
                    // От ящика: слева — окно выдачи, справа — стеллаж.
                    mailboxView.left = windowViewpoint;
                    mailboxView.right = shelvingViewpoint;
                    // Верхнюю стрелку к рабочему столу у ящика не показываем.
                    mailboxView.up = null;
                    if (mailboxView.down == null) mailboxView.down = windowViewpoint;
                    var hudControls = HudControls.Instance;
                    if (hudControls != null) hudControls.BackSuppressed = true;
                    navigator.GoTo(mailboxView, true);
                    if (mailbox != null)
                    {
                        mailbox.ViewClosed += OnFirstMailboxClosed;
                        mailbox.AllRead += OnFirstMailboxAllRead;
                    }
                }
                else if (windowViewpoint != null)
                {
                    navigator.GoTo(windowViewpoint, true);
                }
            }

            var hud = HudControls.Instance;
            if (hud != null) hud.HudSuppressed = false;
            if (marking != null) marking.SetHudVisible(true);
            var rui = FindAnyObjectByType<RadioUI>();
            if (rui != null) rui.SetHudVisible(true);
            if (navigator != null) navigator.SetHudVisible(!startAtMailbox);

            StartCoroutine(RunGame());
        }

        // ---------- игра ----------

        IEnumerator RunGame()
        {
            yield return null;
            for (Day = 1; Day <= days; Day++)
            {
                yield return RunDay();
                if (debtEnding) yield break;
            }

            Ending ending = Fines >= finesForDebts ? Ending.Debts : (Utilized == 0 ? Ending.Promotion : Ending.Routine);
            if (music != null) music.PlayEnding(ending);
            ShowEnding(ending);
        }

        IEnumerator RunDay()
        {
            SelectBannedForDay();
            dayFines.Clear();
            if (blackout != null) blackout.Set(Day == 3);
            ComputerUI.AdvancedStickers = Day >= 2;
            if (marking != null) marking.SetDay(Day);
            WeightLog.Clear();
            if (stamps != null)
                foreach (var s in stamps)
                    if (s != null) s.gameObject.SetActive(s.type == StampType.Weight || Day >= 2);

            if (shutter != null) shutter.Close();
            if (openButton != null) openButton.SetInteractable(true);

            Morning();
            SendMorningLetters();

            phaseHint = "Подготовьте посылки и нажмите кнопку у окна";
            while (shutter != null && !shutter.IsOpen) { UpdateHud(); yield return null; }

            // «Смена N» показывается на чёрном экране перехода. На 2-й и 3-й
            // смене после открытия ставней не повторяем её.
            if (Day == 1)
            {
                var hud = HudControls.Instance;
                if (hud != null) hud.ShowCaption("Смена " + Day, 1.4f);
            }

            // смена длится, пока не обслужены все 5 посетителей.
            // 90 секунд отводится на каждого посетителя (его заказ), а не на всю смену.
            EnsureVisitorCount();
            var order = new List<Request>(todayRequests);
            Shuffle(order);
            var profiles = new List<CustomerProfile>(customers);
            Shuffle(profiles);
            if (order.Count == 0 || profiles.Count == 0)
            {
                Debug.LogWarning("[ShiftManager] Нет заказов или клиентов: смена завершается без обслуживания.");
                if (shutter != null) shutter.Close();
                if (ui != null) { ui.SetOrderTimer(null); ui.HideDialogue(); }
                yield break;
            }
            int visitors = Mathf.Max(1, parcelsPerDay);
            for (int i = 0; i < visitors; i++)
            {
                Request req = i < order.Count ? order[i] : order[order.Count - 1];
                yield return ServeCustomer(req, profiles.Count > 0 ? profiles[i % profiles.Count] : null, i + 1, visitors);
                if (debtEnding) yield break;
                if (i < visitors - 1) yield return Wait(7f);
            }

            if (shutter != null) shutter.Close();
            ui.SetOrderTimer(null);
            ui.HideDialogue();
            EveningCleanup(out _, out _);

            if (Day < days) yield return ShiftTransition(Day + 1);
        }

        IEnumerator ShiftTransition(int nextDay)
        {
            var hud = HudControls.Instance;
            if (hud != null) yield return hud.FadeOut(0.8f);
            if (hud != null) hud.ShowCaption("Смена " + nextDay, 1.2f);
            yield return new WaitForSecondsRealtime(1.8f);
            if (hud != null) yield return hud.FadeIn(0.8f);
        }

        void SelectBannedForDay()
        {
            if (Day == 1)
            {
                Banned = Country.None;
                return;
            }

            // На 2-й и 3-й смене запрещённая страна выбирается случайно.
            // На 3-й смене стараемся не повторять страну 2-й смены.
            Country previous = Banned;
            var candidates = new List<Country>();
            foreach (var country in GameText.AllCountries)
                if (Day < 3 || country != previous) candidates.Add(country);
            if (candidates.Count == 0) candidates.Add(previous);
            Banned = candidates[Random.Range(0, candidates.Count)];
        }

        /// <summary>90 секунд на одного посетителя. Таймер запускается, когда посетитель подошёл к окну.</summary>
        IEnumerator OrderTimerRoutine()
        {
            float left = Mathf.Max(1f, orderSeconds);
            while (left > 0f && !orderTimeUp)
            {
                ui.SetOrderTimer("Клиент будет ждать ещё: " + FormatClock(left));
                left -= Time.deltaTime;
                yield return null;
            }
            if (orderTimeUp) yield break;
            ui.SetOrderTimer("Заказ: 0:00");
            orderTimeUp = true;
            ui.ShowToast("Время на заказ вышло - клиент уходит", new Color(1f, 0.7f, 0.35f), 3f);
        }

        void StopOrderTimer()
        {
            if (orderTimer != null) { StopCoroutine(orderTimer); orderTimer = null; }
            if (ui != null) ui.SetOrderTimer(null);
        }

        static string FormatClock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        /// <summary>корзина/вечерняя утилизация: посылка списана.</summary>
        public void RegisterUtilized()
        {
            Utilized++;
            if (ui != null) ui.ShowToast("Посылка утилизирована", new Color(1f, 0.75f, 0.45f), 2f);
        }

        string DayTitle() => Day == 3 ? "День 3. Последняя смена" : $"День {Day}";

        string TutorialText()
        {
            var sb = new StringBuilder();
            bool modern = computerScreen != null || computer != null; // сцена с компьютером
            if (Day == 1 && modern)
            {
                sb.AppendLine("Посылки выпали из трубы на подушку. Весы стоят справа.");
                sb.AppendLine("Взвесьте каждую коробку и приклейте обязательные наклейки: страну и вес.");
                sb.AppendLine();
                sb.AppendLine("• Нажмите «Маркировка» (или M): слева ячейки наклеек, справа предпросмотр. Выберите наклейку и кликните по коробке.");
                sb.AppendLine("• На первой смене наклейки содержимого ещё не открыты.");
                sb.AppendLine("• На каждого покупателя отводится 90 секунд - таймер показан сверху.");
                sb.AppendLine("• Когда будете готовы - нажмите красную кнопку у окна.");
                sb.AppendLine("• Клиент назовёт код. Найдите заказ в компьютере, положите посылку на прилавок и ответьте «Держите».");
                sb.AppendLine("• Посылки нет? Возьмите помятую коробку из корзины у мусорки и соберите заказ.");
            }
            else if (Day == 1)
            {
                sb.AppendLine("Сегодня на склад пришли 5 посылок. Взвесьте каждую и поставьте штамп веса.");
                sb.AppendLine("Две посылки уже пришли со штампами.");
                sb.AppendLine();
                sb.AppendLine("• ЛКМ - взять предмет, колёсико - ближе/дальше, ПКМ - повернуть.");
                sb.AppendLine("• Штамп веса печатает результат последнего взвешивания.");
                sb.AppendLine("• На каждого покупателя отводится 90 секунд - таймер показан сверху.");
                sb.AppendLine("• Когда будете готовы - нажмите кнопку у окна.");
                sb.AppendLine("• Клиент назовёт посылку: положите её на прилавок и ответьте «Держите».");
                sb.AppendLine("• Если посылки нет - её можно пересобрать из помятой коробки у мусорки.");
            }
            else if (Day == 2)
            {
                sb.AppendLine(modern
                    ? "Новые правила: на посылках нужны все три наклейки - вес, страна и содержимое."
                    : "Новые правила: на посылках нужны все три штампа - вес, страна и содержимое.");
                sb.AppendLine("Страну определяйте по деталям внутри (смотрите справочник).");
                sb.AppendLine();
                sb.AppendLine($"Посылки из {GameText.CountryFrom(Banned)} больше не принимаем - не выдавайте их.");
                sb.AppendLine("Такую коробку можно пересобрать в нужную посылку.");
            }
            else
            {
                sb.AppendLine("Третья смена. Правила те же: страна, содержимое и вес.");
                if (Banned != Country.None)
                    sb.AppendLine($"Посылки из {GameText.CountryFrom(Banned)} по-прежнему не принимаем.");
                sb.AppendLine("• Новых механик маркировки сегодня нет - сохраняем то, что уже работает.");
                sb.AppendLine("• На каждого покупателя отводится 90 секунд - таймер показан сверху.");
                sb.AppendLine("• После пятого покупателя смена завершится автоматически.");
                sb.AppendLine("• Это последняя смена перед итогами.");
            }
            return sb.ToString();
        }

        void SendMorningLetters()
        {
            if (computerScreen == null && mailbox == null) return;
            string subject, body;
            bool modern = computerScreen != null || computer != null;
            string mark = modern ? "наклейки" : "штампа";
            if (Day == 1)
            {
                subject = "Добро пожаловать!";
                body = modern
                    ? "Посылки выпали из трубы на подушку. Весы стоят справа. Взвесь каждую коробку и наклей страну и вес. " +
                      "Клиент назовёт код - найди заказ в компьютере. " +
                      $"Тариф: {basePrice} руб. + {pricePerKg} руб. за каждый начатый килограмм.\n\n" +
                      "За неправильно оформленную посылку - штраф.\n\nНе подведи.\n- Начальник"
                    : "Сегодня придут 5 посылок. Взвесь каждую и поставь штамп веса. " +
                      "За неправильно оформленную посылку - штраф.\n\nНе подведи.\n- Начальник";
            }
            else if (Day == 2)
            {
                subject = "Новые правила маркировки";
                body = $"С сегодняшнего дня на посылках нужны все три {mark}: вес, страна и содержимое.\n\n" +
                       $"Посылки из {GameText.CountryFrom(Banned)} больше не принимаем. Такие клиентам не отдавай.\n\n- Начальник";
            }
            else
            {
                subject = "Последняя смена";
                body = "Сегодня третья смена. Правила маркировки те же: страна, содержимое и вес.\n\n" +
                       (Banned != Country.None
                           ? $"Посылки из {GameText.CountryFrom(Banned)} по-прежнему не принимаем.\n\n"
                           : "") +
                       "Новых механик маркировки нет. На каждого клиента - 90 секунд, после пятого смена завершится автоматически.\n\nУдачи.\n- Начальник";
            }

            if (mailbox != null)
            {
                mailbox.ArchiveAllUnread();
                var pages = new List<LetterContent>();

                LetterContent[] custom = CustomLettersForDay();
                if (custom != null)
                    foreach (var letter in custom)
                        if (letter != null) pages.Add(CopyLetter(letter));

                if (pages.Count > 0) mailbox.DeliverPack(pages);
                return;
            }

            if (computerScreen != null)
            {
                ComputerScreen.SendMail("Начальник отделения", subject, body);
                if (Day == 1) ComputerScreen.SendMail("Справочник стран", "Страны и детали", ReferenceText());
            }
        }

        LetterContent BuildPenaltyLetter(List<string> reasons)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Добрый день, уважаемый сотрудник!");
            sb.AppendLine("К сожалению, вы допустили данные ошибки:");
            int n = 1;
            foreach (var source in reasons)
            {
                if (string.IsNullOrWhiteSpace(source)) continue;
                foreach (var part in source.Split(new[] { "; " }, System.StringSplitOptions.RemoveEmptyEntries))
                {
                    sb.Append(n++).Append(". ").AppendLine(HumanPenalty(part.Trim()));
                }
            }
            sb.AppendLine();
            sb.AppendLine("Ваша репутация в компании понижена. Будьте внимательны.");
            return new LetterContent
            {
                title = "Штраф",
                tag = "fine",
                from = "Отдел кадров Chassis Depot",
                body = sb.ToString()
            };
        }

        static string HumanPenalty(string reason)
        {
            string r = reason.ToLowerInvariant();
            if (r.Contains("запрещённой страны")) return "Выдана посылка из запрещённой страны.";
            if (r.Contains("не та страна")) return "Выдан не тот заказ: неверная страна.";
            if (r.Contains("не то содержимое")) return "Выдан не тот заказ: неверное содержимое.";
            if (r.Contains("не тот вес")) return "Выдан не тот заказ: неверный вес.";
            if (r.Contains("нет наклейки") || r.Contains("нет штампа")) return "На посылке отсутствует обязательная маркировка.";
            if (r.Contains("неверная наклейка страны") || r.Contains("неверный штамп страны")) return "На посылке неверная маркировка страны.";
            if (r.Contains("неверная наклейка содержимого") || r.Contains("неверный штамп содержимого")) return "На посылке неверная маркировка содержимого.";
            if (r.Contains("неверная наклейка веса") || r.Contains("неверный штамп веса")) return "На посылке неверная маркировка веса.";
            if (r.Contains("не заклеена")) return "Посылка была выдана незаклеенной.";
            if (r.Contains("перевес")) return "Вес посылки превышает допустимый.";
            return char.ToUpperInvariant(reason.Length > 0 ? reason[0] : ' ') + (reason.Length > 1 ? reason.Substring(1) : "") + ".";
        }

        LetterContent[] CustomLettersForDay()
        {
            int index = Day - 1;
            if (dayLetters != null && index >= 0 && index < dayLetters.Length)
            {
                var definition = dayLetters[index];
                if (definition != null && definition.pages != null && definition.pages.Count > 0)
                    return definition.pages.ToArray();
            }
            if (customLetterDays == null || index < 0 || index >= customLetterDays.Length) return null;
            var day = customLetterDays[index];
            return day != null ? day.letters : null;
        }

        static LetterContent CopyLetter(LetterContent source)
        {
            if (source == null) return null;
            return new LetterContent
            {
                title = source.title,
                from = source.from,
                body = source.body,
                paperTexture = source.paperTexture,
                table = source.table,
                tag = source.tag
            };
        }

        string ReferenceText()
        {
            var sb = new StringBuilder(computerScreen != null || computer != null
                ? "Страна посылки - страна деталей внутри (смотрите справочник). Детали из разных стран в одну посылку не кладут.\n\n"
                : "Если в посылке есть хоть один такой предмет - она из этой страны.\n\n");
            foreach (var c in GameText.AllCountries)
            {
                sb.Append(GameText.CountryName(c)).Append(": ");
                var names = new List<string>();
                foreach (var go in itemCatalog)
                {
                    var info = go != null ? go.GetComponent<ItemInfo>() : null;
                    if (info != null && info.country == c) names.Add(info.displayName.ToLowerInvariant());
                }
                sb.Append(string.Join(", ", names)).Append(".\n");
            }
            return sb.ToString();
        }

        // ---------- утро: посылки, заказы, помятые коробки ----------

        void Morning()
        {
            todayRequests.Clear();
            var parcels = new List<Parcel>();
            if (displays != null) foreach (var d in displays) if (d != null) d.Restock();

            // места на складе - в случайном порядке
            spawnOrder.Clear();
            if (parcelSpawnPoints != null) for (int i = 0; i < parcelSpawnPoints.Length; i++) spawnOrder.Add(i);
            Shuffle(spawnOrder);

            int bannedIndex = Banned != Country.None ? Random.Range(0, parcelsPerDay) : -1;
            for (int i = 0; i < parcelsPerDay; i++)
            {
                Country c = i == bannedIndex ? Banned : RandomAllowedCountry();
                var contents = GenerateContents(c, out var cat, out var brand);
                var prefab = PrefabFor(contents);
                int targetWeight = PickTargetWeight(contents);
                var p = SpawnParcel(i, contents, prefab, targetWeight);
                if (p == null) continue;
                parcels.Add(p);
                if (i != bannedIndex) todayRequests.Add(NewRequest(c, cat, brand, targetWeight, p, null));
            }

            // клиентов столько же, сколько посылок: 1 просит несуществующую, остальные - пришедшие.
            Shuffle(todayRequests);
            while (todayRequests.Count > parcelsPerDay - 1) todayRequests.RemoveAt(todayRequests.Count - 1);

            // несуществующая посылка: такой комбинации нет среди пришедших
            Request missing = null;
            for (int attempt = 0; attempt < 20 && missing == null; attempt++)
            {
                Country c = RandomAllowedCountry();
                var items = GenerateContents(c, out var cat, out var brand);
                bool exists = false;
                foreach (var p in parcels) if (p.TrueCountry == c && p.TrueCategory == cat) exists = true;
                if (!exists || attempt == 19) missing = NewRequest(c, cat, brand, PickTargetWeight(items), null, items);
            }
            if (missing != null) todayRequests.Add(missing);

            // 2 посылки приходят уже со штампами
            var stampable = new List<Parcel>(parcels);
            Shuffle(stampable);
            for (int i = 0; i < Mathf.Min(prestampedPerDay, stampable.Count); i++) PreStamp(stampable[i]);

            SpawnSpares(missing);
        }

        /// <summary>
        /// страховка: за смену должны прийти ровно 5 посетителей, даже если часть посылок не заспавнилась.
        /// В обычном прохождении здесь ничего не добавляется (4 реальных заказа + 1 отсутствующий уже есть).
        /// </summary>
        void EnsureVisitorCount()
        {
            int target = Mathf.Max(1, parcelsPerDay);
            if (todayRequests.Count >= target) return;

            Debug.LogWarning($"[ShiftManager] Заказов было {todayRequests.Count}, добавляю до {target}, чтобы пришли все 5 посетителей.");
            while (todayRequests.Count < target)
            {
                Country c = RandomAllowedCountry();
                var items = GenerateContents(c, out var cat, out var brand);
                todayRequests.Add(NewRequest(c, cat, brand, PickTargetWeight(items), null, items));
            }
        }

        Country RandomAllowedCountry()
        {
            var list = new List<Country>();
            foreach (var c in GameText.AllCountries) if (c != Banned) list.Add(c);
            return list[Random.Range(0, list.Count)];
        }

        /// <summary>
        /// содержимое посылки из страны c: предмет этой страны + иногда ещё 1-2 той же категории
        /// (общие предметы без страны или такие же этой страны).
        /// </summary>
        List<GameObject> GenerateContents(Country c, out ContentsCategory category, out DetailBrand brand)
        {
            var uniques = Catalog(c, ContentsCategory.None);
            var result = new List<GameObject>();
            if (uniques.Count == 0) { category = ContentsCategory.None; brand = DetailBrand.General; return result; }

            var unique = uniques[Random.Range(0, uniques.Count)];
            var uniqueInfo = unique.GetComponent<ItemInfo>();
            category = uniqueInfo.category;
            brand = uniqueInfo.detailBrand;
            result.Add(unique);

            // В коробке может быть только один характерный бренд: общие детали
            // и детали того же бренда. Это не даёт получить «йаФон + Самсунь».
            var boxBrand = brand;
            var extras = Catalog(Country.None, category);
            extras.AddRange(Catalog(c, category));
            extras.RemoveAll(x =>
            {
                var info = x != null ? x.GetComponent<ItemInfo>() : null;
                if (info == null) return true;
                return info.detailBrand != DetailBrand.General && info.detailBrand != boxBrand;
            });

            int count = Random.value < 0.6f ? Random.Range(1, 3) : 0;
            var used = new HashSet<GameObject>(result);
            for (int i = 0; i < count; i++)
            {
                extras.RemoveAll(x => x == null || used.Contains(x));
                if (extras.Count == 0) break;
                var extra = extras[Random.Range(0, extras.Count)];
                if (boxMass + Mass(result) + extra.GetComponent<ItemInfo>().Mass <= maxParcelWeight)
                {
                    result.Add(extra);
                    used.Add(extra);
                }
            }
            return result;
        }

        readonly List<int> spawnOrder = new List<int>();

        Request NewRequest(Country c, ContentsCategory cat, DetailBrand brand, float weight, Parcel p, List<GameObject> items)
        {
            var r = new Request { country = c, category = cat, brand = brand, weight = weight, parcel = p, items = items };
            r.price = basePrice + pricePerKg * Mathf.Max(1, Mathf.CeilToInt(weight - 0.001f));
            for (int attempt = 0; attempt < 100; attempt++)
            {
                var cb = new StringBuilder();
                for (int i = 0; i < ComputerScreen.CodeLength; i++) cb.Append(CodeChars[Random.Range(0, CodeChars.Length)]);
                string code = cb.ToString();
                bool used = false;
                foreach (var o in todayRequests) if (o.code == code) used = true;
                if (!used) { r.code = code; break; }
            }
            return r;
        }

        /// <summary>средняя коробка (для пересборки и расчётов).</summary>
        GameObject MiddlePrefab => parcelPrefabs != null && parcelPrefabs.Length > 0
            ? parcelPrefabs[Mathf.Min(1, parcelPrefabs.Length - 1)] : parcelPrefab;

        static float BoxMass(GameObject prefab)
        {
            var rb = prefab != null ? prefab.GetComponent<Rigidbody>() : null;
            return rb != null ? rb.mass : 1f;
        }

        /// <summary>вес посылки из набора 1, 2, 3, 4 или 5 кг.</summary>
        int PickTargetWeight(List<GameObject> items)
        {
            float contents = Mass(items);
            int start = Random.Range(0, 5);
            int[] choices = { 1, 2, 3, 4, 5 };
            for (int i = 0; i < choices.Length; i++)
            {
                int w = choices[(start + i) % choices.Length];
                if (w > contents + 0.12f) return w;
            }
            return 5;
        }

        /// <summary>коробка по содержимому: мелочь - в маленькую, много или крупное - в большую.</summary>
        GameObject PrefabFor(List<GameObject> items)
        {
            if (parcelPrefabs == null || parcelPrefabs.Length == 0) return parcelPrefab;
            float maxDim = 0f;
            foreach (var it in items) maxDim = Mathf.Max(maxDim, ItemSize(it));
            int size = 1;
            if (items.Count <= 2 && maxDim <= 0.12f) size = 0;
            else if (items.Count >= 4 || maxDim > 0.2f) size = 2;
            size = Mathf.Clamp(size, 0, parcelPrefabs.Length - 1);
            return parcelPrefabs[size] != null ? parcelPrefabs[size] : MiddlePrefab;
        }

        /// <summary>наибольший горизонтальный размер предмета (м) - по мешам префаба.</summary>
        static float ItemSize(GameObject prefab)
        {
            float m = 0f;
            if (prefab == null) return m;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Vector3 s = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale);
                m = Mathf.Max(m, Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)));
            }
            return m;
        }

        /// <summary>предметы каталога: страна (None - только общие) и категория (None - любая).</summary>
        List<GameObject> Catalog(Country country, ContentsCategory category)
        {
            var list = new List<GameObject>();
            if (itemCatalog == null) return list;
            foreach (var go in itemCatalog)
            {
                var info = go != null ? go.GetComponent<ItemInfo>() : null;
                if (info == null || info.country != country) continue;
                if (category != ContentsCategory.None && info.category != category) continue;
                list.Add(go);
            }
            return list;
        }

        static float Mass(List<GameObject> items)
        {
            float m = 0f;
            foreach (var go in items) { var info = go.GetComponent<ItemInfo>(); if (info != null) m += info.Mass; }
            return m;
        }

        Parcel SpawnParcel(int index, List<GameObject> contents, GameObject prefab, int targetWeight)
        {
            if (prefab == null || parcelSpawnPoints == null || parcelSpawnPoints.Length == 0) return null;
            int slot = spawnOrder.Count > 0 ? spawnOrder[index % spawnOrder.Count] : index;
            Transform at = parcelSpawnPoints[slot % parcelSpawnPoints.Length];
            var go = Instantiate(prefab, at.position + Vector3.up * 0.01f, at.rotation * Quaternion.Euler(0f, Random.Range(-6f, 6f), 0f));
            go.name = $"Посылка {Day}-{index + 1}";
            var parcel = go.GetComponent<Parcel>();
            var box = go.GetComponent<TapedBox>();
            if (parcel == null || box == null)
            {
                Debug.LogWarning($"[ShiftManager] Префаб {prefab.name} не содержит Parcel/TapedBox, посылка пропущена.");
                Destroy(go);
                return null;
            }
            box.SetPendingContents(contents);
            // Пустая коробка всегда 0.5 кг. Вес содержимого подгоняем так,
            // чтобы итог посылки был ровно 1/2/3/4/5 кг.
            float contentMass = Mathf.Max(0.001f, Mass(contents));
            box.SetContentMassScale((targetWeight - box.emptyMass) / contentMass);
            box.SetBaseMass(box.emptyMass);
            return parcel;
        }

        void PreStamp(Parcel p)
        {
            int slot = 0;
            foreach (var t in RequiredStamps())
            {
                p.ApplyStampOnFace(t, p.TrueCountry, p.TrueDetailBrand, Mathf.Round(p.TrueWeight * 100f) / 100f, slot++);
            }
            p.SetMeasuredWeight(p.TrueWeight);
        }

        void SpawnSpares(Request missing)
        {
            if (spareSpawnPoints == null || spareSpawnPoints.Length == 0) return;
            var sparePrefab = parcelPrefab != null ? parcelPrefab : MiddlePrefab;
            if (sparePrefab == null) return;
            for (int i = 0; i < spareSpawnPoints.Length; i++)
            {
                var at = spareSpawnPoints[i];
                // Дополнительные коробки ставим на пол без наклона: наклон и спавн
                // внутри корзины ломали ориентацию скотча и зажимали коллайдеры.
                var go = Instantiate(sparePrefab, at.position + Vector3.up * 0.02f,
                                     at.rotation * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                go.name = "Помятая коробка";
                var p = go.GetComponent<Parcel>();
                p.isSpare = true;
                var box = go.GetComponent<TapedBox>();
                box.spawnContentsOnStart = false;
                box.SetPendingContents(null);
                float target = i == 0 && missing != null ? missing.weight : 1f;
                StartCoroutine(FillSpare(box, i == 0 && missing != null ? missing.items : null, target));
            }
        }

        IEnumerator FillSpare(TapedBox box, List<GameObject> needed, float targetWeight)
        {
            yield return null; // после Start коробки
            if (box == null) yield break;
            box.OpenInstantly();

            // хлам: нужные для пересборки предметы + случайные
            // первая коробка в корзине содержит ровно то, что нужно для отсутствующего заказа;
            // остальные - хлам, чтобы игрок искал нужную коробку.
            var junk = new List<GameObject>();
            if (needed != null) junk.AddRange(needed);
            int extra = needed == null && itemCatalog != null && itemCatalog.Length > 0
                ? Random.Range(1, 3) : 0;
            for (int i = 0; i < extra; i++) junk.Add(itemCatalog[Random.Range(0, itemCatalog.Length)]);
            Shuffle(junk);
            float junkMass = Mathf.Max(0.001f, Mass(junk));
            box.SetContentMassScale((targetWeight - box.emptyMass) / junkMass);
            box.SetBaseMass(box.emptyMass);
            for (int i = 0; i < junk.Count; i++) box.SpawnInside(junk[i], i, junk.Count);
        }

        void EveningCleanup(out int utilizedToday, out int leftoverToday)
        {
            utilizedToday = 0;
            leftoverToday = 0;
            foreach (var p in new List<Parcel>(Parcel.All))
            {
                if (p == null) continue;
                if (!p.isSpare && !p.Delivered)
                {
                    // «утилизация» - это невыданный заказ. Лишняя посылка, которую никто
                    // не заказывал (пятая на складе или запрещённая страна), не должна
                    // лишать игрока концовки «Повышение».
                    if (IsRequestedToday(p)) { utilizedToday++; Utilized++; }
                    else { leftoverToday++; Leftovers++; }
                }
                Destroy(p.gameObject);
            }
            // хлам, который валяется по комнате
            foreach (var info in FindObjectsByType<ItemInfo>())
                if (info != null && info.gameObject.activeInHierarchy && info.GetComponentInParent<Parcel>() == null) Destroy(info.gameObject);
            if (printers != null) foreach (var pr in printers) if (pr != null) pr.ClearLoose();
            foreach (var st in FindObjectsByType<Sticker>()) if (st != null) Destroy(st.gameObject);
            foreach (var l in FindObjectsByType<Letter>())
            {
                if (l == null) continue;
                if (mailbox != null && l.transform.IsChildOf(mailbox.transform)) continue;
                if (l.GetComponentInParent<DeskLetterArchive>() != null) continue;
                if (l.Content != null && l.Content.from != "Справочник стран") Destroy(l.gameObject);
            }
        }

        bool IsRequestedToday(Parcel p)
        {
            foreach (var r in todayRequests)
                if (r != null && r.parcel == p) return true;
            return false;
        }

        // ---------- клиент ----------

        IEnumerator ServeCustomer(Request req, CustomerProfile profile, int visitorNumber, int visitorCount)
        {
            if (profile == null) yield break;
            if (customerEntry == null || customerStand == null || customerExit == null)
            {
                Debug.LogWarning("[ShiftManager] Не заданы точки входа/стоянки/выхода клиента: посетитель пропущен.");
                yield break;
            }
            handover = 0;
            var c = Customer.Create(profile, customerEntry.position, customerEntry.rotation, customerScale);
            phaseHint = "";
            yield return c.WalkTo(customerStand.position);
            c.Face(customerStand.position - customerStand.forward);
            if (navigator != null && windowViewpoint != null && !navigator.IsOverridden) navigator.GoTo(windowViewpoint);

            // персональный таймер заказа: 90 секунд на этого посетителя, начиная с прихода к окну
            orderTimeUp = false;

            // покупатель ждёт, пока по нему кликнут: разговор начинается только тогда
            bool clicked = false;
            c.Clicked += () => clicked = true;
            c.WaitingForClick = true;
            phaseHint = "Кликните по покупателю";
            float waitStart = Time.time;
            while (!clicked && !orderTimeUp && Time.time - waitStart < 25f) yield return null;
            c.WaitingForClick = false;
            if (orderTimeUp)
            {
                yield return TimeoutLeave(c, profile, profile.displayName);
                yield break;
            }

            string who = string.IsNullOrWhiteSpace(profile.displayName) ? "Клиент" : profile.displayName;
            current = req;
            currentWho = who;

            yield return ServeOrder(req, profile, c, who);

            StopOrderTimer();
            orderTimeUp = false;
        }

        IEnumerator ServeOrder(Request req, CustomerProfile profile, Customer c, string who)
        {
            if (ui != null) ui.SetDialogueSkin(profile);
            ui.Say(who, Fill(CustomerProfile.Pick(profile.greetings), req, Detail.None));
            yield return WaitForDialogue(0.35f);

            Detail missing;
            if (CodesActive)
            {
                // со светом клиент называет код, а данные заказа - в компьютере
                missing = profile.omitsOneDetail ? Detail.Code : Detail.None;
                string codeLine = CustomerProfile.Pick(missing == Detail.Code ? profile.codeLinesPartial : profile.codeLines);
                if (!string.IsNullOrEmpty(codeLine) && codeLine != "...")
                    ui.Say(who, Fill(codeLine, req, missing));
                phaseHint = "Найдите заказ по коду в компьютере";
            }
            else
            {
                missing = profile.omitsOneDetail ? (Detail)Random.Range(1, 4) : Detail.None;
                ui.Say(who, Fill(Description(profile, missing), req, missing));
            }
            currentMissing = missing;
            ui.SetOrder("Заказ: " + who, OrderText(req, missing));

            // 1. уточнить / «Сейчас проверю»
            int pick = -1;
            while (true)
            {
                if (orderTimeUp) break;
                var ch = new List<GameUI.Choice>();
                if (missing == Detail.Code)
                    ch.Add(new GameUI.Choice("А можете код сказать, пожалуйста?", () => pick = 2));
                else if (missing != Detail.None)
                    ch.Add(new GameUI.Choice("Уточните, пожалуйста", () => pick = 0));
                ch.Add(new GameUI.Choice("Сейчас проверю", () => pick = 1));
                ui.ShowChoices(ch);
                pick = -1;
                while (pick < 0 && !orderTimeUp) yield return null;
                if (pick == 0)
                {
                    ui.Say(who, Fill(CustomerProfile.Pick(profile.clarifyAnswers), req, missing));
                    yield return WaitForDialogue(0.3f);
                    missing = Detail.None;
                    currentMissing = missing;
                    ui.SetOrder("Заказ: " + who, OrderText(req, missing));
                    continue;
                }
                if (pick == 2)
                {
                    // Часть кода клиент больше не называет сам: игрок должен попросить.
                    string fullCode = profile.codeLines != null && profile.codeLines.Length > 0
                        ? CustomerProfile.Pick(profile.codeLines)
                        : "Код: {code}.";
                    ui.Say(who, Fill(fullCode, req, Detail.None));
                    yield return WaitForDialogue(0.35f);
                    missing = Detail.None;
                    currentMissing = missing;
                    ui.SetOrder("Заказ: " + who, OrderText(req, missing));
                    continue;
                }
                break;
            }
            if (orderTimeUp)
            {
                yield return TimeoutLeave(c, profile, who);
                yield break;
            }
            ui.Say(who, CustomerProfile.Pick(profile.waitReplies));
            yield return WaitForDialogue(0.3f);

            // 2. «Держите» / «Ещё не пришла»
            int answer = -1;
            yield return ChooseGiveOrNot(a => answer = a, "Извините, ваша посылка ещё не пришла");
            if (orderTimeUp)
            {
                yield return TimeoutLeave(c, profile, who);
                yield break;
            }
            if (answer == 1) { yield return GiveParcel(req, who, profile, false, c); yield return Leave(c); yield break; }

            ui.Say(who, CustomerProfile.Pick(profile.recheckRequests));
            yield return WaitForDialogue(0.3f);

            // 3. «Приходите позже» / «Сейчас посмотрю» (пересборка)
            pick = -1;
            ui.ShowChoices(new List<GameUI.Choice>
            {
                new GameUI.Choice("Приходите позже, вашей посылки нет", () => pick = 0),
                new GameUI.Choice("Хорошо, сейчас посмотрю", () => pick = 1),
            });
            while (pick < 0 && !orderTimeUp) yield return null;
            if (orderTimeUp)
            {
                yield return TimeoutLeave(c, profile, who);
                yield break;
            }

            if (pick == 0)
            {
                if (req.parcel != null)
                    AddFine("Посылка этого клиента была на складе, а вы его отправили");
                ui.Say(who, CustomerProfile.Pick(profile.angryFarewells));
                yield return WaitForDialogue(0.8f);
                yield return Leave(c);
                yield break;
            }

            // Таймер заказа стартует только когда покупатель попросил
            // перепроверить/пересобрать посылку, а не с момента подхода к окну.
            if (orderTimer == null)
                orderTimer = StartCoroutine(OrderTimerRoutine());

            ui.Say(who, CustomerProfile.Pick(profile.repackThanks));
            yield return WaitForDialogue(0.3f);
            if (music != null) music.PlayRepack();
            answer = -1;
            var routine = StartCoroutine(ChooseGiveOrNot(a => answer = a, "Не получилось, извините"));
            // пересборка идёт внутри того же 90-секундного таймера заказа
            while (answer < 0 && !orderTimeUp) yield return null;
            StopCoroutine(routine);
            ui.HideChoices();
            if (music != null) music.Stop();
            if (orderTimeUp)
            {
                yield return TimeoutLeave(c, profile, who);
                yield break;
            }

            if (answer == 1) yield return GiveParcel(req, who, profile, true, c);
            else
            {
                ui.Say(who, CustomerProfile.Pick(profile.angryFarewells));
                yield return WaitForDialogue(0.8f);
            }
            yield return Leave(c);
        }

        /// <summary>варианты «Держите» (доступно, когда на прилавке лежит посылка) и отказ. 1 - отдать, 0 - отказ.</summary>
        IEnumerator ChooseGiveOrNot(System.Action<int> result, string refuseLabel)
        {
            int pick = -1;
            bool lastHas = !HasParcelOnCounter();
            while (pick < 0 && !orderTimeUp)
            {
                bool has = HasParcelOnCounter();
                if (has != lastHas)
                {
                    lastHas = has;
                    ui.ShowChoices(new List<GameUI.Choice>
                    {
                        new GameUI.Choice(has ? "Держите" : "Держите (положите посылку на прилавок)", () => pick = 1, has),
                        new GameUI.Choice(refuseLabel, () => pick = 0),
                    });
                }
                yield return null;
            }
            result(orderTimeUp ? 0 : pick);
        }

        bool HasParcelOnCounter() => ParcelOnCounter() != null;

        Parcel ParcelOnCounter()
        {
            if (windowZone == null) return null;
            foreach (var d in windowZone.PlacedItems)
            {
                if (d == null) continue;
                var p = d.GetComponent<Parcel>();
                if (p != null && !p.Delivered) return p;
            }
            return null;
        }

        IEnumerator GiveParcel(Request req, string who, CustomerProfile profile, bool repack, Customer customer)
        {
            var parcel = ParcelOnCounter();
            if (parcel == null) yield break;
            handover++;
            var reasons = Evaluate(parcel, req);
            parcel.Delivered = true;

            // клиент забирает посылку (и то, что лежит в открытой коробке)
            foreach (var r in parcel.Box.LooseItemsInside()) Destroy(r.gameObject);
            Destroy(parcel.gameObject);

            // Ручная оплата терминалом убрана: посылка выдаётся сразу.
            StopOrderTimer();

            if (reasons.Count == 0)
            {
                if (repack) { GoodRepacks++; ui.ShowToast("Пересобрано верно! Это зачтётся.", new Color(0.5f, 1f, 0.5f)); }
                else ui.ShowToast("Посылка выдана верно", new Color(0.6f, 1f, 0.6f), 2.5f);
                ui.Say(who, CustomerProfile.Pick(profile.farewells));
            }
            else
            {
                AddFine(string.Join("; ", reasons));
                ui.Say(who, CustomerProfile.Pick(profile.angryFarewells));
            }
            yield return WaitForDialogue(0.9f);
        }

                /// <summary>
        /// что видно в карточке заказа. с компьютером - код (данные появятся, когда заказ найдут в компьютере),
        /// без него - то, что назвал клиент (не названное - «?»). внизу - нужные наклейки.
        /// </summary>
        string OrderText(Request r, Detail missing)
        {
            const string unknown = "<color=#c0392b>? (уточните)</color>";
            var sb = new StringBuilder();
            bool modern = computerScreen != null || computer != null;
            if (CodesActive)
            {
                string code = missing == Detail.Code ? "?? " + unknown : r.code;
                sb.Append("Код: ").Append(code).Append('\n');
                if (r.lookedUp && missing != Detail.Code)
                {
                    sb.Append(GameText.CountryName(r.country)).Append(", ").Append(GameText.DetailBrandName(r.brand)).Append('\n');
                    sb.Append(GameText.Kg(r.weight)).Append(", ").Append(GameText.Rub(r.price)).Append('\n');
                }
                else sb.Append("<color=#555>Найдите заказ в компьютере</color>\n\n");
            }
            else
            {
                sb.Append("Страна: ").Append(missing == Detail.Country ? unknown : GameText.CountryName(r.country)).Append('\n');
                sb.Append("Внутри: ").Append(missing == Detail.Contents ? unknown : GameText.DetailBrandName(r.brand)).Append('\n');
                sb.Append("Вес: ").Append(missing == Detail.Weight ? unknown : GameText.KgApprox(r.weight)).Append('\n');
            }
            var stamps = new List<string>();
            foreach (var t in RequiredStamps()) stamps.Add(GameText.StampName(t).ToLowerInvariant());
            sb.Append("<size=85%><color=#555>").Append(modern ? "Наклейки: " : "Штампы: ").Append(string.Join(", ", stamps)).Append("</color></size>");
            return sb.ToString();
        }

        /// <summary>поиск заказа в компьютере (вызывает ComputerUI).</summary>
        string LookupOrder(string code)
        {
            foreach (var r in todayRequests)
            {
                if (r.code != code) continue;
                r.lookedUp = true;
                if (r == current && currentMissing != Detail.Code) ui.SetOrder("Заказ: " + currentWho, OrderText(r, currentMissing));
                return $"<b>Заказ {r.code}</b>\n\n" +
                       $"Страна: {GameText.CountryName(r.country)}\n" +
                       $"Внутри: {GameText.DetailBrandName(r.brand)}\n" +
                       $"Вес: {GameText.Kg(r.weight)}\n\n" +
                       $"<color=#ffd166>К оплате: {GameText.Rub(r.price)}</color>";
            }
            return null;
        }

        IEnumerator TimeoutLeave(Customer c, CustomerProfile profile, string who)
        {
            StopOrderTimer();
            // Клиент не должен молча исчезать: сначала злая реплика, потом уход.
            if (ui != null && profile != null && profile.angryFarewells != null &&
                profile.angryFarewells.Length > 0)
            {
                ui.Say(who, CustomerProfile.Pick(profile.angryFarewells));
                yield return WaitForDialogue(0.9f);
            }
            yield return Leave(c);
        }

        IEnumerator Leave(Customer c)
        {
            StopOrderTimer();
            orderTimeUp = false;
            ui.HideDialogue();
            ui.SetOrder(null, null);
            phaseHint = "";
            current = null;
            if (c != null)
            {
                yield return c.WalkTo(customerExit.position);
                Destroy(c.gameObject);
            }
            yield return Wait(0.8f);
        }

        // ---------- проверка посылки ----------

        List<StampType> RequiredStamps()
        {
            // по заданию: 1-я смена - страна и вес; со 2-й - ещё и содержимое.
            var list = new List<StampType> { StampType.Country, StampType.Weight };
            if (Day >= 2) list.Add(StampType.Contents);
            return list;
        }

        static bool CategoryMatches(ContentsCategory mark, ContentsCategory actual)
        {
            // в интерфейсе три ячейки содержимого: платы и модули объединены.
            if (mark == actual) return true;
            if (mark == ContentsCategory.Boards && actual == ContentsCategory.Modules) return true;
            if (mark == ContentsCategory.Modules && actual == ContentsCategory.Boards) return true;
            return false;
        }

        List<string> Evaluate(Parcel p, Request req)
        {
            var reasons = new List<string>();
            if (p.Box.IsCut) reasons.Add("посылка не заклеена");

            Country c = p.TrueCountry;
            DetailBrand brand = p.TrueDetailBrand;
            float w = p.TrueWeight;

            if (Banned != Country.None && c == Banned) reasons.Add($"посылка из запрещённой страны ({GameText.CountryName(c)})");
            if (c != req.country) reasons.Add($"не та страна: нужна из {GameText.CountryFrom(req.country)}");
            // В первую смену содержимое не проверяется: важны только страна и вес.
            if (Day >= 2 && brand != req.brand) reasons.Add($"не то содержимое: нужно «{GameText.DetailBrandName(req.brand)}»");
            if (Mathf.Abs(w - req.weight) > requestWeightTolerance) reasons.Add("не тот вес");
            // допуск на погрешность float при сборке ровно 5 кг
            if (w > maxParcelWeight + 0.01f) reasons.Add($"перевес (больше {GameText.Kg(maxParcelWeight)})");

            foreach (var t in RequiredStamps())
            {
                bool modern = computerScreen != null || computer != null;
                if (!p.Stamps.TryGetValue(t, out var s)) { reasons.Add(modern ? $"нет наклейки «{GameText.StampName(t)}»" : $"нет штампа «{GameText.StampName(t)}»"); continue; }
                switch (t)
                {
                    case StampType.Weight:
                        if (float.IsNaN(s.weight)) reasons.Add(modern ? "на наклейке веса нет веса (посылку не взвесили)" : "на штампе веса нет веса (посылку не взвесили)");
                        else if (Mathf.Abs(s.weight - w) > stampWeightTolerance) reasons.Add(modern ? $"неверная наклейка веса ({GameText.Kg(s.weight)})" : $"неверный штамп веса ({GameText.Kg(s.weight)})");
                        break;
                    case StampType.Country:
                        if (s.country != c) reasons.Add(modern ? $"неверная наклейка страны ({GameText.CountryName(s.country)})" : $"неверный штамп страны ({GameText.CountryName(s.country)})");
                        break;
                    case StampType.Contents:
                        if (s.brand != brand) reasons.Add($"неверная наклейка содержимого ({GameText.DetailBrandName(s.brand)})");
                        break;
                }
            }
            return reasons;
        }

        void AddFine(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason) || debtEnding) return;

            // Один заказ — один штраф и один листок. Все недочёты этого заказа
            // перечисляются в одном письме.
            Fines++;
            FineLog.Add($"День {Day}: {reason}");
            dayFines.Add(reason);

            // Пятый штраф уже не присылает листок с описанием: вместо него
            // приходит только письмо начальника об увольнении.
            if (Fines >= finesForDebts)
            {
                BeginDebtEnding();
                return;
            }

            DeliverFineLetter(reason);
        }

        void DeliverFineLetter(string reason)
        {
            var page = BuildPenaltyLetter(new List<string> { reason });
            if (mailbox != null)
            {
                mailbox.Deliver(page);
                return;
            }
            if (computerScreen != null)
                ComputerScreen.SendMail("Бухгалтерия", $"Штраф, день {Day}",
                    Capitalize(reason) + $"\n\nВсего штрафов: {Fines}.");
        }

        static string Capitalize(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        // ---------- реплики ----------

        static string Description(CustomerProfile p, Detail missing)
        {
            switch (missing)
            {
                case Detail.Country: return CustomerProfile.Pick(p.descriptionsNoCountry);
                case Detail.Contents: return CustomerProfile.Pick(p.descriptionsNoContents);
                case Detail.Weight: return CustomerProfile.Pick(p.descriptionsNoWeight);
                default: return CustomerProfile.Pick(p.descriptions);
            }
        }

        static string Fill(string template, Request r, Detail missing)
        {
            if (string.IsNullOrEmpty(template)) return "";
            string missingText = missing == Detail.Country ? "Из " + GameText.CountryFrom(r.country)
                               : missing == Detail.Contents ? "Внутри " + GameText.CategoryLower(r.category)
                               : missing == Detail.Weight ? "Весит " + GameText.Kg(r.weight)
                               : missing == Detail.Code ? "Код " + r.code
                               : "";
            return template
                .Replace("{countryFrom}", GameText.CountryFrom(r.country))
                .Replace("{country}", GameText.CountryName(r.country))
                .Replace("{contents}", GameText.CategoryLower(r.category))
                .Replace("{Contents}", GameText.CategoryName(r.category))
                .Replace("{weightExact}", GameText.Kg(r.weight))
                .Replace("{weight}", GameText.Kg(r.weight))
                .Replace("{codePartial}", r.code != null && r.code.Length >= 2 ? r.code.Substring(0, 2) : "")
                .Replace("{code}", r.code ?? "")
                .Replace("{missing}", missingText);
        }

        // ---------- концовка: долги ----------

        void BeginDebtEnding()
        {
            if (debtEnding) return;
            debtEnding = true;
            StopOrderTimer();
            if (shutter != null) shutter.Close();
            if (openButton != null) openButton.SetInteractable(false);
            if (ui != null) ui.SetOrder(null, null);
            if (HudControls.Instance != null) HudControls.Instance.SetTask("Проверьте почтовый ящик");
            StartCoroutine(DebtEndingRoutine());
        }

        IEnumerator DebtEndingRoutine()
        {
            yield return Wait(1.0f);

            var bossLetter = new LetterContent
            {
                title = "Увольнение",
                from = "Начальник отделения",
                body = "Вы получили пятый штраф за смену.\n\n" +
                       "Руководство приняло решение расторгнуть с вами договор. " +
                       "Заберите личные вещи и покиньте отделение.\n\n" +
                       "- Начальник отделения",
                tag = "debt"
            };

            if (mailbox != null)
            {
                // В ящике на этот момент должно остаться только письмо
                // начальника: предыдущие штрафы уходят в стопку на столе.
                mailbox.ArchiveAllUnread();
                mailbox.Deliver(bossLetter);
                yield break;
            }

            // На случай сцены без почтового ящика - даём прочитать письмо
            // через экран компьютера или сразу переходим к развязке.
            if (computerScreen != null)
                ComputerScreen.SendMail(bossLetter.from, bossLetter.title, bossLetter.body);
            yield return Wait(1.0f);
            OnDebtBossLetterRead();
        }

        void OnMailPageRead(LetterContent page)
        {
            if (debtEnding && !debtDialogueStarted && page != null && page.tag == "debt")
                OnDebtBossLetterRead();
        }

        void OnDebtBossLetterRead()
        {
            if (!debtEnding || debtDialogueStarted) return;
            debtDialogueStarted = true;
            StartCoroutine(DebtDialogueRoutine());
        }

        IEnumerator DebtDialogueRoutine()
        {
            if (HudControls.Instance != null) HudControls.Instance.SetTask(null);
            if (ui != null) ui.SetOrder(null, null);
            yield return Wait(0.35f);

            // Разговор идёт уже не у окна, поэтому показываем диалог везде.
            GameUI.NearCustomer = () => true;
            if (ui != null)
            {
                ui.Say("Вы", "Нет.. нет, нет, простите пожалуйста! Мне не оплатить эти штрафы, пощадите!");
                // 100 листков появляются по одному с очень короткой задержкой.
                StartCoroutine(SpawnDebtImagesRoutine(100, 0.018f));
                ui.BringDialogueToFront();
                yield return WaitForDialogue(0.55f);
            }
            else
            {
                StartCoroutine(SpawnDebtImagesRoutine(100, 0.018f));
            }

            yield return new WaitForSeconds(1.5f);

            if (HudControls.Instance != null)
                yield return HudControls.Instance.FadeOut(1.0f);
            if (ui != null) ui.HideDialogue();

            ShowEnding(Ending.Debts);
        }

        IEnumerator SpawnDebtImagesRoutine(int count, float delay)
        {
            var canvas = ui != null ? ui.CanvasRoot as RectTransform : null;
            if (canvas == null) yield break;

            Sprite debt = Resources.Load<Sprite>("Debt");
            float w = canvas.rect.width, h = canvas.rect.height;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Долг", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(canvas, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(Random.Range(-0.04f * w, 1.04f * w),
                    Random.Range(-0.04f * h, 1.04f * h));
                float size = Random.Range(90f, 210f);
                float aspect = debt != null && debt.rect.height > 1f
                    ? debt.rect.width / debt.rect.height : 1.65f;
                rt.sizeDelta = new Vector2(size, size / Mathf.Max(0.2f, aspect));
                rt.localScale = new Vector3(3.5f, 3.5f, 1f);
                rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-55f, 55f));

                var image = go.GetComponent<Image>();
                image.sprite = debt;
                image.preserveAspect = true;
                image.raycastTarget = false;
                image.color = debt != null ? Color.white : new Color(0.8f, 0.15f, 0.15f, 0.9f);
                rt.SetAsLastSibling();
                if (ui != null) ui.BringDialogueToFront();
                yield return new WaitForSecondsRealtime(delay);
            }
        }

        // ---------- концовка ----------

        void ShowEnding(Ending e)
        {
            if (debtEndingShown) return;
            debtEndingShown = true;

            string title, body;
            switch (e)
            {
                case Ending.Debts:
                    title = "Долги.";
                    body = "Пятый штраф стал последним. Вас уволили, а долги остались.\n\n" +
                           "Ставни опущены. Отделение закрыто.";
                    break;
                case Ending.Promotion:
                    title = "Повышение!";
                    body = "Ни одна посылка не была утилизирована. Начальник хвалит нас и повышает.\n\n" +
                           "- Молодец! Ни одна посылка не была утилизирована - вот это я понимаю, профессионализм!";
                    break;
                default:
                    title = "Рутина.";
                    body = "Мы продолжаем работать так же, в маленькой будке.\n\n" +
                           "- Я продолжил работу в этом месте. Мне здесь нравится.";
                    break;
            }
            body += $"\n\nШтрафов: {Fines}. Утилизировано посылок: {Utilized}. Лишних со склада: {Leftovers}. Удачных пересборок: {GoodRepacks}.";
            ui.ShowPanel(title, body, null, "В главное меню", false, EndingToMenu);
            ui.BringPanelToFront();
        }

        void EndingToMenu()
        {
            StartCoroutine(EndingToMenuRoutine());
        }

        IEnumerator EndingToMenuRoutine()
        {
            var hud = HudControls.Instance;
            if (hud != null) yield return hud.FadeOut(0.7f);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // ---------- вспомогательное ----------

        void Update() => UpdateHud();

        void UpdateHud()
        {
            if (marking != null) marking.SetDeskAvailable(AtWorkDesk);
            if (ui == null || Day < 1) return;
            string banned = Banned != Country.None ? $"   Запрещено: {GameText.CountryName(Banned)}" : "";
            ui.SetHud($"День {Mathf.Min(Day, days)} из {days}{banned}\n<size=80%>{phaseHint}</size>");
        }

        static IEnumerator Wait(float s) { yield return new WaitForSeconds(s); }

        /// <summary>Дождаться, пока реплика полностью напечатается, и дать игроку дочитать.</summary>
        IEnumerator WaitForDialogue(float extra)
        {
            if (ui != null)
            {
                float started = Time.unscaledTime;
                while (ui.IsTyping && Time.unscaledTime - started < 30f)
                    yield return null;
            }
            yield return Wait(Mathf.Max(0.05f, extra));
        }

        static void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}

