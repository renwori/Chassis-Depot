using System.Collections;
using System.Collections.Generic;
using System.Text;
using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// пункт выдачи комплектующих для телефонов (без дней, бесконечная смена).
    /// посылки стоят на стеллажах, на их наклейках часть данных может быть стёрта.
    /// покупатели-телефоны приходят двух видов:
    ///  • за посылкой - диктуют шестизначный код, посылку ищут в компьютере;
    ///  • за покупкой - называют товар и страну, товар берут с витрины и упаковывают в коробку из трубы.
    /// отдать можно только заклеенную коробку с полной и верной наклейкой (товар, страна, вес товара).
    /// оплата - сумму набирает игрок на терминале, покупатель прикладывает голову к NFC.
    /// </summary>
    public class PickupGame : MonoBehaviour
    {
        [Header("склад")]
        [Tooltip("коробки: маленькая, средняя, большая")]
        public GameObject[] parcelPrefabs;
        [Tooltip("места на стеллажах (имя места = как его пишет компьютер, например «Стеллаж 2, полка 1»)")]
        public Transform[] shelfSpots;
        [Tooltip("все товары (детали) с ItemInfo")]
        public GameObject[] itemCatalog;
        public DisplayStock[] displays;
        public int startParcels = 6;
        [Tooltip("если посылок на складе меньше - привозят новые")]
        public int minParcels = 3;
        [Range(0f, 1f)] public float erasedChance = 0.65f;

        [Header("окно выдачи")]
        public DropZone windowZone;
        public WindowShutter shutter;
        public PressButton openButton;
        public Transform customerEntry, customerStand, customerExit;
        public CustomerProfile[] customers;
        public float customerScale = 0.85f;

        [Header("остальное")]
        public CameraNavigator navigator;
        public CameraViewpoint windowViewpoint;
        public PaymentTerminal payment;
        public CameraViewpoint paymentViewpoint;
        public DragController hand;
        [Tooltip("приближение к рабочему столу (меню «Взаимодействовать» на коробке)")]
        public ClickZoom deskZoom;
        [Tooltip("рабочий стол: коробка здесь - при клике показывается меню")]
        public Bounds deskArea = new Bounds(Vector3.zero, Vector3.one);

        [Header("правила")]
        [Range(0f, 1f)] public float purchaseChance = 0.35f;
        [Tooltip("насколько вес на наклейке может отличаться от настоящего (г)")]
        public int gramsTolerance = 3;
        public bool autoStart = true;

        [Header("смена")]
        public int customersPerShift = 5;
        [Tooltip("зарплата за верно обслуженного покупателя (руб.)")]
        public int salaryPerClient = 500;
        [Tooltip("штраф за ошибку (руб.)")]
        public int finePerMistake = 200;
        [Tooltip("через сколько секунд после начала смены приходит письмо с обучением")]
        public float tutorialDelay = 20f;
        [Tooltip("приближение к монитору (стартовый экран)")]
        public ClickZoom computerZoom;
        public ComputerScreen computerScreen;
        [Tooltip("куда отъезжает камера от монитора в начале смены")]
        public CameraViewpoint workViewpoint;
        [Tooltip("звонок у окна: покупатель звонит, когда подошёл и ждёт")]
        public ServiceBell bell;
        public float bellRepeat = 10f;

        bool waitingForEnd, endRequested, shiftStarted;
        public int CorrectServed { get; private set; }

        public int Fines { get; private set; }
        public int Served { get; private set; }
        public readonly List<string> FineLog = new List<string>();

        enum Kind { Pickup, Purchase }

        class Order
        {
            public Kind kind;
            public string code;
            public Parcel parcel;
            public ItemInfo item;
            public string product;
            public Country country;
            public int grams;
            public int price;
            public string spot;
            public LabelData arrived;   // наклейка, с которой посылка пришла (часть данных может быть стёрта)
            public bool requested, lookedUp;
        }

        readonly List<Order> orders = new List<Order>();
        Order current;
        bool codeMissing;
        string currentWho;
        GameUI ui;
        string phaseHint = "";
        const string CodeChars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";

        // ---------- старт ----------

        void Start()
        {
            ui = GameUI.Instance != null ? GameUI.Instance : FindAnyObjectByType<GameUI>();
            if (hand == null) hand = FindAnyObjectByType<DragController>();

            DragController.BeforePickUp = OnBeforePickUp;
            DragController.HeldClick = OnHeldClick;
            // диалог - только у окна (и у терминала оплаты)
            GameUI.NearCustomer = () => navigator == null || ((navigator.Current == windowViewpoint || navigator.Current == paymentViewpoint) && ClickZoom.Active == null);
            // на рабочем столе (в приближении) - обычное перетаскивание с зажатой лкм
            DragController.UsePhysicsDrag = d => deskZoom != null && ClickZoom.Active == deskZoom;
            DragController.GameHint = s => ui.ShowToast(s, new Color(1f, 0.9f, 0.6f), 3f);

            ComputerScreen.Products = new List<string>();
            foreach (var go in itemCatalog) { var i = go != null ? go.GetComponent<ItemInfo>() : null; if (i != null) ComputerScreen.Products.Add(i.displayName); }
            ComputerScreen.PriceOf = PriceOf;
            ComputerScreen.Lookup = LookupOrder;

            foreach (var d in displays)
            {
                if (d == null) continue;
                d.fillOnStart = false;
                d.onSpawn = g => { var info = g.GetComponent<ItemInfo>(); if (info != null) info.InitRandom(); ItemHome.Set(g); };
                d.Restock();
            }

            for (int i = 0; i < startParcels; i++) SpawnParcel();
            if (openButton != null) openButton.Pressed += () =>
            {
                if (waitingForEnd) { endRequested = true; return; } // второе нажатие в конце смены - завершить
                if (shutter != null) shutter.OpenAuto();
            };
            if (autoStart) StartCoroutine(Run());
        }

        void OnDestroy()
        {
            GameUI.NearCustomer = null;
            if (DragController.BeforePickUp == (System.Func<Draggable, RaycastHit, bool>)OnBeforePickUp) DragController.BeforePickUp = null;
            DragController.HeldClick = null;
        }

        // ---------- клики ----------

        bool OnBeforePickUp(Draggable d, RaycastHit hit)
        {
            // коробка на рабочем столе: «Взаимодействовать» (камера к столу) или «Взять»
            if (deskZoom == null || d.GetComponent<TapedBox>() == null) return false;
            if (ClickZoom.Active == deskZoom || !deskArea.Contains(d.transform.position)) return false;
            var hud = HudControls.Instance;
            if (hud == null) return false;
            hud.ShowMenu(new List<GameUI.Choice>
            {
                new GameUI.Choice("Взаимодействовать", () => deskZoom.Enter()),
                new GameUI.Choice("Взять", () => { if (d != null) hand.PickUp(d); }),
            });
            return true;
        }

        bool OnHeldClick(Draggable held, RaycastHit hit)
        {
            var sticker = held.GetComponent<Sticker>();
            if (sticker == null) return false;
            var parcel = hit.collider.GetComponentInParent<Parcel>();
            if (parcel == null) return false;
            hand.CancelHold();           // наклейка больше не в руке
            sticker.StickTo(parcel, hit.point);
            return true;
        }

        // ---------- склад ----------

        int PriceOf(string product)
        {
            foreach (var go in itemCatalog)
            {
                var i = go != null ? go.GetComponent<ItemInfo>() : null;
                if (i != null && i.displayName == product)
                    return Mathf.RoundToInt((300f + i.baseGrams * 6f) / 50f) * 50;
            }
            return 500;
        }

        string NewCode()
        {
            for (int attempt = 0; attempt < 100; attempt++)
            {
                var sb = new StringBuilder();
                for (int i = 0; i < ComputerScreen.CodeLength; i++) sb.Append(CodeChars[Random.Range(0, CodeChars.Length)]);
                string c = sb.ToString();
                if (!orders.Exists(o => o.code == c)) return c;
            }
            return "000000";
        }

        bool SpotFree(Transform spot)
        {
            var hits = Physics.OverlapBox(spot.position + Vector3.up * 0.1f, new Vector3(0.17f, 0.08f, 0.12f), spot.rotation, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits) if (h.attachedRigidbody != null) return false;
            return true;
        }

        GameObject BoxFor(GameObject item)
        {
            if (parcelPrefabs == null || parcelPrefabs.Length == 0) return null;
            float size = 0f;
            foreach (var mf in item.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null) { var s = mf.sharedMesh.bounds.size; size = Mathf.Max(size, Mathf.Max(s.x, s.z)); }
            int i = size <= 0.11f ? 0 : (size <= 0.2f ? 1 : 2);
            return parcelPrefabs[Mathf.Clamp(i, 0, parcelPrefabs.Length - 1)];
        }

        /// <summary>привезти посылку на свободное место стеллажа.</summary>
        Order SpawnParcel()
        {
            var free = new List<Transform>();
            foreach (var s in shelfSpots) if (s != null && SpotFree(s)) free.Add(s);
            if (free.Count == 0 || itemCatalog.Length == 0) return null;
            var spot = free[Random.Range(0, free.Count)];

            var itemPrefab = itemCatalog[Random.Range(0, itemCatalog.Length)];
            var boxPrefab = BoxFor(itemPrefab);
            if (boxPrefab == null) return null;
            var go = Instantiate(boxPrefab, spot.position + Vector3.up * 0.005f, spot.rotation * Quaternion.Euler(0f, Random.Range(-4f, 4f), 0f));
            var parcel = go.GetComponent<Parcel>();
            var box = go.GetComponent<TapedBox>();

            var item = Instantiate(itemPrefab);
            item.name = itemPrefab.name;
            var info = item.GetComponent<ItemInfo>();
            info.InitRandom();
            box.PutInside(item);
            ItemHome.Set(item, box);

            var o = new Order
            {
                kind = Kind.Pickup, code = NewCode(), parcel = parcel, item = info,
                product = info.displayName, country = info.country, grams = info.Grams,
                price = PriceOf(info.displayName), spot = spot.name,
            };
            go.name = "Посылка " + o.code;
            o.arrived = new LabelData { product = o.product, country = o.country, grams = o.grams, code = o.code };
            if (Random.value < erasedChance)
            {
                switch (Random.Range(0, 3))
                {
                    case 0: o.arrived.productErased = true; break;
                    case 1: o.arrived.countryErased = true; break;
                    default: o.arrived.gramsErased = true; break;
                }
            }
            parcel.ApplyLabelOnFace(o.arrived);
            orders.Add(o);
            return o;
        }

        int ParcelsInStock() => orders.FindAll(o => o.kind == Kind.Pickup && !o.requested && o.parcel != null && !o.parcel.Delivered).Count;

        void Restock()
        {
            int added = 0;
            while (ParcelsInStock() < minParcels && SpawnParcel() != null) added++;
            if (added > 0) ui.ShowToast($"На склад привезли новые посылки: {added}", new Color(0.7f, 0.9f, 1f), 3f);
            foreach (var d in displays) if (d != null) d.RefillMissing();
        }

        // ---------- смена ----------

        IEnumerator Run()
        {
            yield return null;
            var hud = HudControls.Instance;

            // 1. старт: камера у монитора, «Выйти на смену» / «Выйти на выходной»
            bool started = false;
            if (computerScreen != null)
            {
                // камера с первого кадра стоит вплотную к монитору (стартовая точка обзора), экран - на весь кадр
                if (hand != null) hand.enabled = false;
                bool fromStartView = workViewpoint != null && navigator != null && navigator.Current != workViewpoint;
                if (!fromStartView && computerZoom != null) { computerZoom.locked = true; computerZoom.Enter(); }
                computerScreen.ShowStartScreen(() => started = true);
                while (!started) yield return null;
                if (computerZoom != null) computerZoom.locked = false;

                // катсцена: полосы, титр, камера медленно отъезжает от монитора к рабочему месту
                if (hud != null) { hud.SetCinematic(true); hud.ShowCaption("Смена начинается", 1.4f); }
                float oldDur = navigator != null ? navigator.transitionDuration : 0.6f;
                if (navigator != null) navigator.transitionDuration = 2.6f;
                if (fromStartView) navigator.GoTo(workViewpoint);
                else if (computerZoom != null) computerZoom.Exit();
                yield return new WaitForSeconds(2.8f);
                if (navigator != null) navigator.transitionDuration = oldDur;
                if (hud != null) hud.SetCinematic(false);
                if (hand != null) hand.enabled = true;
            }

            // 2. изучить рабочее место, потом письмо начальника с обучением
            shiftStarted = true;
            if (hud != null) hud.SetTask("Изучите рабочее место");
            yield return new WaitForSeconds(tutorialDelay);
            bool read = false;
            var tutorial = ComputerScreen.SendMail("Начальник смены", "Добро пожаловать! Как здесь всё устроено", TutorialText());
            System.Action<ComputerScreen.MailMessage> onRead = m => { if (m == tutorial) read = true; };
            ComputerScreen.MailOpened += onRead;
            ui.ShowToast("Новое письмо от начальника - откройте «Почту» на компьютере", new Color(1f, 0.93f, 0.6f), 5f);
            if (hud != null) hud.SetTask("Прочитайте письмо начальника (компьютер → «Почта»)");
            while (!read && (shutter == null || !shutter.IsOpen)) yield return null;
            ComputerScreen.MailOpened -= onRead;

            if (hud != null) hud.SetTask("Нажмите кнопку «Открыть окно», когда будете готовы");
            while (shutter != null && !shutter.IsOpen) yield return null;

            // 3. покупатели
            var profiles = new List<CustomerProfile>(customers);
            int served = 0, shuffled = 0;
            while (served < customersPerShift)
            {
                if (hud != null) hud.SetTask($"Обслужите покупателей: {served} из {customersPerShift}");
                if (shuffled % profiles.Count == 0) Shuffle(profiles);
                var order = NextOrder();
                if (order == null) { yield return new WaitForSeconds(2f); Restock(); continue; }
                yield return Serve(order, profiles[shuffled % profiles.Count]);
                shuffled++;
                served++;
                Restock();
                if (served < customersPerShift) yield return new WaitForSeconds(1.5f);
            }

            // 4. смену можно завершить - кнопкой у окна
            ComputerScreen.SendMail("Начальник смены", "Смену можно завершать",
                "Покупатели на сегодня закончились, спасибо за работу.\n\n" +
                "Чтобы завершить смену, нажмите кнопку «Открыть окно» ещё раз - окно закроется, и я пришлю чек с зарплатой.\n\n- Начальник");
            ui.ShowToast("Новое письмо: смену можно завершить", new Color(1f, 0.93f, 0.6f), 5f);
            if (hud != null) hud.SetTask("Завершите смену: нажмите кнопку «Открыть окно» ещё раз");
            endRequested = false;
            waitingForEnd = true;
            while (!endRequested) yield return null;
            waitingForEnd = false;
            if (hud != null) hud.SetTask(null);
            ClickZoom.ExitActive();
            if (hand != null) { hand.CancelHold(); hand.enabled = false; }
            ui.HideDialogue();
            ui.SetOrder(null, null);

            // 5. катсцена конца смены: окно закрывается, камера отъезжает на общий план будки, экран гаснет
            if (hud != null) hud.SetCinematic(true);
            if (navigator != null && windowViewpoint != null) navigator.GoTo(windowViewpoint);
            yield return new WaitForSeconds(0.9f);
            if (shutter != null) shutter.Close();
            yield return new WaitForSeconds(0.6f);
            if (hud != null) hud.ShowCaption("Смена окончена", 2f);
            float oldDuration = navigator != null ? navigator.transitionDuration : 0.6f;
            if (navigator != null)
            {
                navigator.transitionDuration = 4f;
                Vector3 from = new Vector3(0.1f, 2.15f, -1.7f), at = new Vector3(0.4f, 1.0f, 2.2f);
                navigator.BeginOverride(from, Quaternion.LookRotation(at - from), 62f);
            }
            yield return new WaitForSeconds(2.2f);
            if (hud != null) yield return hud.FadeOut(1.8f);
            if (navigator != null) navigator.transitionDuration = oldDuration;
            if (hud != null) hud.SetCinematic(false);

            // чек: цифры набегают от нуля
            int salary = CorrectServed * salaryPerClient;
            int fines = Fines * finePerMistake;
            int total = salary - fines;
            ui.ShowPanel("Чек за смену", ReceiptText(0f, salary, fines, total), null, "Новая смена", false,
                () => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex));
            ui.BringPanelToFront();
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 1.6f)
            {
                ui.SetPanelBody(ReceiptText(Mathf.SmoothStep(0f, 1f, t), salary, fines, total));
                yield return null;
            }
            ui.SetPanelBody(ReceiptText(1f, salary, fines, total));
        }

        /// <summary>текст чека; k - доля «набежавших» сумм (0..1).</summary>
        string ReceiptText(float k, int salary, int fines, int total)
        {
            int s = Mathf.RoundToInt(salary * k), f = Mathf.RoundToInt(fines * k), tot = Mathf.RoundToInt(total * k);
            var sb = new StringBuilder();
            sb.AppendLine($"Обслужено верно: <b>{CorrectServed}</b> из {customersPerShift}");
            sb.AppendLine();
            sb.AppendLine($"Зарплата: {CorrectServed} × {GameText.Rub(salaryPerClient)} = <color=#7bd88f>{GameText.Rub(s)}</color>");
            sb.AppendLine($"Штрафы: {Fines} × {GameText.Rub(finePerMistake)} = <color=#ff8a80>{(f > 0 ? "-" : "")}{GameText.Rub(f)}</color>");
            foreach (var line in FineLog) sb.AppendLine("<size=75%><color=#aaa>   • " + line + "</color></size>");
            sb.AppendLine();
            sb.AppendLine($"<size=120%><b>Итого: <color={(total >= 0 ? "#7bd88f" : "#ff8a80")}>{GameText.Rub(tot)}</color></b></size>");
            return sb.ToString();
        }

        static string TutorialText()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Привет! Ты работаешь в пункте выдачи комплектующих для телефонов. Вот как здесь всё устроено.");
            sb.AppendLine();
            sb.AppendLine("<b>Управление</b>");
            sb.AppendLine("• Стрелки по краям экрана - перейти к другому месту.");
            sb.AppendLine("• Клик по предмету - взять в руку. Синий силуэт показывает, куда он встанет, клик - поставить. Зажми ПКМ - рассмотреть предмет, колёсико - повернуть.");
            sb.AppendLine("• Клик по монитору - компьютер, по стеллажу - подойти ближе. ПКМ или «Назад» - отойти.");
            sb.AppendLine("• Карточку заказа можно свернуть клавишей Tab.");
            sb.AppendLine();
            sb.AppendLine("<b>Покупатели</b>");
            sb.AppendLine("• Нажми кнопку «Открыть окно». Когда покупатель подойдёт - кликни по нему, чтобы поговорить.");
            sb.AppendLine("• За посылкой: покупатель диктует код. Найди его в «Поиске посылки» - там стеллаж, полка и данные заказа.");
            sb.AppendLine("• Покупка: возьми товар с витрины и упакуй в коробку из трубы (красная кнопка у рабочего стола).");
            sb.AppendLine();
            sb.AppendLine("<b>Посылка</b>");
            sb.AppendLine("• На коробке нужна наклейка: товар, страна и вес товара. Если что-то стёрто: страну смотри в справочнике по деталям, вес - взвесь сам товар, товар - загляни в коробку.");
            sb.AppendLine("• Клик по коробке на рабочем столе → «Взаимодействовать». Там предметы таскаются зажатой ЛКМ: нож по скотчу - вскрыть, скотч по шву закрытой коробки - заклеить, клик по крышке - открыть или закрыть.");
            sb.AppendLine("• Наклейку печатает «Печать наклеек»: возьми её из принтера и кликни ею по коробке.");
            sb.AppendLine();
            sb.AppendLine("<b>Выдача</b>");
            sb.AppendLine("• Заклеенную коробку - на прилавок и ответь «Держите».");
            sb.AppendLine("• Зарплата - за каждого верно обслуженного покупателя, за ошибки - штрафы.");
            sb.AppendLine();
            sb.AppendLine("Удачной смены!\n- Начальник");
            return sb.ToString();
        }

        Order NextOrder()
        {
            var pickups = orders.FindAll(o => o.kind == Kind.Pickup && !o.requested && o.parcel != null && !o.parcel.Delivered);
            if (pickups.Count > 0 && Random.value >= purchaseChance) return pickups[Random.Range(0, pickups.Count)];

            // покупка: товар, который сейчас лежит на витрине
            var onDisplay = new List<ItemInfo>();
            foreach (var d in displays)
            {
                if (d == null) continue;
                foreach (var g in d.Items())
                {
                    if (!g.activeInHierarchy || g.transform.parent != null) continue;
                    var info = g.GetComponent<ItemInfo>();
                    var home = g.GetComponent<ItemHome>();
                    if (info != null && home != null && Vector3.Distance(g.transform.position, home.position) < 0.05f) onDisplay.Add(info);
                }
            }
            if (onDisplay.Count == 0) return pickups.Count > 0 ? pickups[0] : null;
            var pick = onDisplay[Random.Range(0, onDisplay.Count)];
            var o = new Order { kind = Kind.Purchase, product = pick.displayName, country = pick.country, price = PriceOf(pick.displayName) };
            orders.Add(o);
            return o;
        }

        // ---------- покупатель ----------

        IEnumerator Serve(Order order, CustomerProfile profile)
        {
            order.requested = true;
            var c = Customer.Create(profile, customerEntry.position, customerEntry.rotation, customerScale);
            phaseHint = "";
            yield return c.WalkTo(customerStand.position);
            yield return c.TurnToFace(customerStand.position - customerStand.forward);
            yield return c.Hop();

            // разговор начинается, когда игрок кликнет по покупателю
            bool clicked = false;
            c.Clicked += () => clicked = true;
            c.WaitingForClick = true;
            phaseHint = "Кликните по покупателю";
            float nextRing = 0f;
            while (!clicked)
            {
                // покупатель звонит в звонок: сразу и потом время от времени, пока его не заметят
                if (bell != null && Time.time >= nextRing) { bell.Ring(); nextRing = Time.time + bellRepeat; }
                yield return null;
            }

            string who = profile.displayName;
            current = order;
            currentWho = who;
            ui.Say(who, CustomerProfile.Pick(profile.greetings));
            yield return new WaitForSeconds(1.6f);

            codeMissing = order.kind == Kind.Pickup && profile.omitsOneDetail;
            string line = order.kind == Kind.Pickup
                ? CustomerProfile.Pick(codeMissing ? profile.codeLinesPartial : profile.codeLines)
                : CustomerProfile.Pick(profile.purchaseLines);
            ui.Say(who, Fill(line, order));
            UpdateCard();
            phaseHint = order.kind == Kind.Pickup ? "Найдите посылку по коду в компьютере" : "Найдите товар на витрине и упакуйте его";

            int pick = -1;
            while (true)
            {
                var ch = new List<GameUI.Choice>();
                if (codeMissing) ch.Add(new GameUI.Choice("Уточните код, пожалуйста", () => pick = 0));
                ch.Add(new GameUI.Choice(order.kind == Kind.Pickup ? "Сейчас поищу" : "Сейчас соберу", () => pick = 1));
                pick = -1;
                ui.ShowChoices(ch);
                while (pick < 0) yield return null;
                if (pick == 0)
                {
                    ui.Say(who, Fill(CustomerProfile.Pick(profile.clarifyAnswers), order).Replace("{missing}", "Код " + order.code));
                    codeMissing = false;
                    UpdateCard();
                    continue;
                }
                break;
            }
            ui.Say(who, CustomerProfile.Pick(profile.waitReplies));

            int answer = -1;
            yield return ChooseGiveOrNot(a => answer = a);
            if (answer == 1) yield return Give(order, who, profile, c);
            else
            {
                AddFine("покупатель ушёл без заказа");
                ui.Say(who, CustomerProfile.Pick(profile.angryFarewells));
                yield return new WaitForSeconds(1.5f);
                if (order.kind == Kind.Pickup) order.requested = false; // посылка остаётся, за ней придут ещё раз
            }
            yield return Leave(c);
        }

        IEnumerator ChooseGiveOrNot(System.Action<int> result)
        {
            int pick = -1;
            bool lastHas = ParcelOnCounter() == null;
            while (pick < 0)
            {
                bool has = ParcelOnCounter() != null;
                if (has != lastHas)
                {
                    lastHas = has;
                    ui.ShowChoices(new List<GameUI.Choice>
                    {
                        new GameUI.Choice(has ? "Держите" : "Держите (поставьте коробку на прилавок)", () => pick = 1, has),
                        new GameUI.Choice("Извините, не могу выдать", () => pick = 0),
                    });
                }
                yield return null;
            }
            result(pick);
        }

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

        IEnumerator Give(Order order, string who, CustomerProfile profile, Customer customer)
        {
            var parcel = ParcelOnCounter();
            if (parcel == null) yield break;
            var reasons = Evaluate(parcel, order);
            parcel.Delivered = true;
            foreach (var go in parcel.Box.CurrentContents()) if (go != null && go.scene.IsValid()) Destroy(go);
            Destroy(parcel.gameObject);

            if (payment != null && payment.powered) yield return Payment(order, who, profile, customer);

            Served++;
            if (reasons.Count == 0)
            {
                CorrectServed++;
                OrderGood?.Invoke();
                ui.ShowToast("Заказ выдан верно", new Color(0.6f, 1f, 0.6f), 2.5f);
                ui.Say(who, CustomerProfile.Pick(profile.farewells));
            }
            else
            {
                AddFine(string.Join("; ", reasons));
                ui.Say(who, CustomerProfile.Pick(profile.angryFarewells));
            }
            yield return new WaitForSeconds(1.8f);
        }

        IEnumerator Payment(Order order, string who, CustomerProfile profile, Customer customer)
        {
            ui.Say(who, CustomerProfile.Pick(profile.payLines));
            ui.HideChoices();
            phaseHint = "Наберите сумму заказа на терминале и нажмите OK";
            ClickZoom.ExitActive();
            if (navigator != null && paymentViewpoint != null) navigator.GoTo(paymentViewpoint);

            int sum = -1;
            System.Action<int> handler = s => sum = s;
            payment.Submitted += handler;
            payment.Begin();
            while (sum < 0 && payment.powered) yield return null;
            payment.Submitted -= handler;
            if (sum < 0) yield break;

            if (sum != order.price)
                AddFine($"неверная сумма оплаты: {GameText.Rub(sum)} вместо {GameText.Rub(order.price)}");
            if (customer != null && payment.nfcPoint != null) yield return customer.TouchHeadTo(payment.nfcPoint.position, payment.Paid);
            else payment.Paid();
            yield return new WaitForSeconds(0.6f);
            payment.Stop();
            phaseHint = "";
            // после подтверждения оплаты камера возвращается к окну выдачи
            if (navigator != null && windowViewpoint != null) navigator.GoTo(windowViewpoint);
        }

        IEnumerator Leave(Customer c)
        {
            ui.HideDialogue();
            ui.SetOrder(null, null);
            phaseHint = "";
            current = null;
            if (payment != null && payment.IsWaiting) payment.Stop();
            if (c != null)
            {
                yield return c.WalkTo(customerExit.position);
                Destroy(c.gameObject);
            }
        }

        // ---------- проверка ----------

        List<string> Evaluate(Parcel p, Order o)
        {
            var reasons = new List<string>();
            if (p.Box.IsCut) reasons.Add("коробка не заклеена");

            var items = p.Items();
            ItemInfo item = null;
            if (o.kind == Kind.Pickup)
            {
                if (o.item != null && items.Contains(o.item)) item = o.item;
                else reasons.Add("в коробке не тот товар (это чужая посылка)");
            }
            else
            {
                if (items.Count == 0) reasons.Add("коробка пустая");
                else
                {
                    item = items.Find(i => i.displayName == o.product && i.country == o.country);
                    if (item == null)
                    {
                        var sameProduct = items.Find(i => i.displayName == o.product);
                        if (sameProduct == null) reasons.Add($"не тот товар: нужен «{o.product.ToLowerInvariant()}»");
                        else { reasons.Add($"товар не из {GameText.CountryFrom(o.country)}"); item = sameProduct; }
                    }
                }
            }
            if (items.Count > 1) reasons.Add("в коробке лишние товары");

            var L = p.Label;
            if (L == null) reasons.Add("на коробке нет наклейки");
            else if (!L.Complete) reasons.Add("на наклейке не хватает данных");
            else if (item != null)
            {
                if (L.product != item.displayName) reasons.Add($"на наклейке не тот товар ({L.product.ToLowerInvariant()})");
                if (L.country != item.country) reasons.Add($"на наклейке не та страна ({GameText.CountryName(L.country)})");
                if (Mathf.Abs(L.grams - item.Grams) > gramsTolerance) reasons.Add($"на наклейке неверный вес ({L.grams} г, а на самом деле {item.Grams} г)");
            }
            return reasons;
        }

        /// <summary>заказ выдан верно / штраф (звуки).</summary>
        public static event System.Action OrderGood, FineAdded;

        void AddFine(string reason)
        {
            Fines++;
            FineAdded?.Invoke();
            FineLog.Add(reason);
        }

        // ---------- компьютер и карточка заказа ----------

        string LookupOrder(string code)
        {
            var o = orders.Find(x => x.kind == Kind.Pickup && x.code == code);
            if (o == null || o.parcel == null || o.parcel.Delivered) return null;
            o.lookedUp = true;
            if (o == current) UpdateCard();
            var a = o.arrived;
            const string none = "<color=#c0392b>нет данных</color>";
            return $"<b>Заказ {o.code}</b>\n\nМесто: <b>{o.spot}</b>\n\n" +
                   $"Товар: {(a.productErased ? none : a.product)}\n" +
                   $"Страна: {(a.countryErased ? none : GameText.CountryName(a.country))}\n" +
                   $"Вес товара: {(a.gramsErased ? none : a.grams + " г")}\n\n" +
                   $"К оплате: <b>{GameText.Rub(o.price)}</b>";
        }

        void UpdateCard()
        {
            var o = current;
            if (o == null) return;
            const string unknown = "<color=#c0392b>?</color>";
            var sb = new StringBuilder();
            if (o.kind == Kind.Pickup)
            {
                sb.Append("Код: ").Append(codeMissing ? o.code.Substring(0, 3) + "??? <color=#c0392b>(уточните)</color>" : o.code).Append('\n');
                if (o.lookedUp && !codeMissing)
                {
                    var a = o.arrived;
                    sb.Append(o.spot).Append('\n');
                    sb.Append(a.productErased ? unknown : a.product).Append(", ")
                      .Append(a.countryErased ? unknown : GameText.CountryName(a.country)).Append(", ")
                      .Append(a.gramsErased ? unknown : a.grams + " г").Append('\n');
                    sb.Append("К оплате: ").Append(GameText.Rub(o.price));
                }
                else sb.Append("<color=#555>Найдите заказ в компьютере</color>");
            }
            else
            {
                sb.Append("Купить: ").Append(o.product.ToLowerInvariant()).Append('\n');
                sb.Append("Страна: ").Append(GameText.CountryName(o.country)).Append('\n');
                sb.Append("<color=#555>Цена - в прайс-листе</color>");
            }
            ui.SetOrder((o.kind == Kind.Pickup ? "Посылка: " : "Покупка: ") + currentWho, sb.ToString());
        }

        static string Fill(string t, Order o)
        {
            string product = o.product ?? "";
            return t.Replace("{codePartial}", o.code != null && o.code.Length >= 3 ? o.code.Substring(0, 3) : "")
                    .Replace("{code}", o.code ?? "")
                    .Replace("{Product}", product)
                    .Replace("{product}", product.ToLowerInvariant())
                    .Replace("{countryFrom}", GameText.CountryFrom(o.country))
                    .Replace("{country}", GameText.CountryName(o.country));
        }

        // ---------- вспомогательное ----------

        void Update()
        {
            if (ui == null) return;
            if (!shiftStarted || ui.PanelOpen) { ui.SetHud(""); return; }
            ui.SetHud($"Штрафы: {Fines}   Обслужено: {Served}\n<size=80%>{phaseHint}</size>");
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
