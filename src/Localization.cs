using System;
using System.Collections.Generic;
using ColossalFramework.Globalization;

namespace SmoothTurn
{
    /// <summary>
    /// Localization for Realistic Vehicle Motion.
    /// Supports 9 languages plus "follow game". Cities: Skylines is made
    /// by Colossal Order (Finland), so Finnish is included.
    /// Long changelog text is zh/zht/en only; others fall back to English.
    /// </summary>
    public static class L
    {
        public const int Auto = 0, Chinese = 1, English = 2, Spanish = 3,
                         French = 4, German = 5, Russian = 6, Japanese = 7, Finnish = 8,
                         ChineseTraditional = 9;

        private static bool _inited;
        private static string _lang = "en";

        public static event Action LanguageChanged;

        private static readonly Dictionary<string, Dictionary<string, string>> Table =
            new Dictionary<string, Dictionary<string, string>>();

        static L()
        {
            Add("modDesc",
                "使车辆变道更加平缓自然，高速公路上呈现轻柔转向手感；路口转弯保持原版轨迹。",
                "Smoother, more natural lane changes with gentle steering feel at highway speed; junction turns keep vanilla behaviour.",
                "Cambios de carril más suaves y naturales con dirección ligera en autopista; los giros en cruces mantienen el comportamiento original.",
                "Changements de voie plus souples et naturels avec une direction légère à grande vitesse ; les virages aux carrefours restent originaux.",
                "Sanftere, natürlichere Spurwechsel mit leichter Lenkung bei Tempo; Abbiegen an Kreuzungen bleibt original.",
                "Более плавные и естественные смены полосы с лёгким рулём на скорости; повороты на перекрёстках остаются оригинальными.",
                "車線変更をより滑らかで自然に。高速走行時の軽いステアリング感；交差点の旋回は標準のまま。",
                "Sujuvampia ja luonnollisempia kaistanvaihtoja kevyellä ohjauksella suurella nopeudella; risteyksissä kääntyminen pysyy alkuperäisenä.",
                "讓車輛變道更為平緩自然，高速公路上呈現輕柔的轉向手感；路口轉彎保持原版軌跡。");
            // v1.0.9 - categories that the AVO magic-number switch mis-filed.
            // Full nine languages so no visible label falls back to English.
            Add("catRocket",
                "航天火箭", "Launch vehicles", "Vehículos espaciales",
                "Véhicules spatiaux", "Raumfahrzeuge", "Космические аппараты",
                "ロケット", "Avaruusalukset", "航天火箭");
            Add("catBalloon",
                "气球 / 飞艇", "Balloons & blimps", "Globos y dirigibles",
                "Ballons et dirigeables", "Ballons und Luftschiffe", "Воздушные шары и дирижабли",
                "気球・飛行船", "Ilmapallot ja ilmalaivat", "氣球 / 飛艇");
            Add("catMeteor",
                "陨石 / 涡流", "Meteors & vortices", "Meteoros y vórtices",
                "Météores et tourbillons", "Meteore und Wirbel", "Метеориты и вихри",
                "隕石・渦", "Meteoriit ja pyörteet", "隕石 / 渦流");

            Add("groupMain",
                "Realistic Vehicle Motion · 变道与让行",
                "Realistic Vehicle Motion · Lane Change & Yielding",
                "Realistic Vehicle Motion · Cambio y Cesión",
                "Realistic Vehicle Motion · Changement et Priorité",
                "Realistic Vehicle Motion · Spurwechsel und Vorrang",
                "Realistic Vehicle Motion · Смена и Уступка",
                "Realistic Vehicle Motion · 車線変更と譲行",
                "Realistic Vehicle Motion · Kaistanvaihto ja Väistäminen",
                "Realistic Vehicle Motion · 變道與讓行");
            Add("groupAux",
                "车头平滑与诊断（高级）",
                "Heading Smoothing & Diagnostics (Advanced)",
                "Suavidad de dirección y diagnóstico (avanzado)",
                "Direction et diagnostic (avancé)",
                "Lenkung und Diagnose (erweitert)",
                "Руль и диагностика (дополнительно)",
                "ステアリング平滑化と診断（詳細）",
                "Ohjauksen pehmennys ja diagnostiikka (lisäasetukset)",
                "車頭平滑與診斷（進階）");

            Add("pathCheck",
                "启用平滑变道", "Enable smooth lane changes",
                "Activar cambios suaves", "Activer les changements souples", "Sanfte Spurwechsel aktivieren",
                "Включить плавную смену", "スムーズな車線変更を有効化", "Ota sujuvat kaistanvaihdot käyttöön",
                "啟用平滑變道");
            Add("yieldCheck",
                "启用变道让行", "Enable merge yielding",
                "Activar cesión al incorporarse", "Activer la priorité d'insertion", "Vorrang beim Einfädeln",
                "Включить уступание", "合流時の譲行を有効化", "Ota väistäminen käyttöön",
                "啟用變道讓行");
            Add("factorLabel",
                "变道距离倍率", "Lane-change distance multiplier",
                "Multiplicador de distancia", "Multiplicateur de distance", "Spurwechsel-Distanzmultiplikator",
                "Множитель дистанции смены", "車線変更距離倍率", "Kaistanvaihdon etäisyyskerroin",
                "變道距離倍率");
            Add("emergencyCheck",
                "应急车辆优先让行", "Emergency vehicle yielding",
                "Ceder el paso a vehículos de emergencia", "Priorité aux véhicules d'urgence",
                "Vorrang für Einsatzfahrzeuge", "Уступка экстренным машинам",
                "緊急車両への道譲り", "Ensiajoneuvojen väistäminen",
                "緊急車輛優先讓行");
            Add("headingCheck",
                "启用车头转向平滑", "Enable heading smoothing",
                "Activar suavidad de dirección", "Activer la direction souple", "Sanfte Lenkung aktivieren",
                "Включить плавность руля", "ステアリング平滑化を有効化", "Ota ohjauksen pehmennys käyttöön",
                "啟用車頭轉向平滑");
            Add("headingLevelLabel",
                "车头平滑强度", "Heading smoothing intensity",
                "Intensidad de dirección", "Intensité de direction", "Lenkungs-Intensität",
                "Сила плавности руля", "ステアリング強度", "Ohjauksen voimakkuus",
                "車頭平滑強度");
            Add("perfPresetLabel",
                "性能预设（一键切换）", "Performance preset (one click)",
                "Preajuste de rendimiento (un clic)", "Préréglage de performance (un clic)", "Leistungsprofil (mit einem Klick)",
                "Профиль производительности (в один клик)", "パフォーマンス設定（ワンクリック）", "Suorituskykyasetus (yhdellä napsautuksella)",
                "效能預設（一鍵切換）");
            Add("ttPerfPreset",
                "低=只开平滑变道、其余全部关闭；中=全部开启、所有值取推荐；高=全部开启、可调项全部拉满（应急限速不变）。手改任一开关会变为「自定义」。",
                "Low = smooth lane changes only, all else off; Medium = everything on at recommended values; High = everything on with all settings maxed (emergency speed cap unchanged). Editing any single switch switches to Custom.",
                "Bajo = solo cambios de carril suaves, todo lo demás apagado; Medio = todo activado con valores recomendados; Alto = todo activado con todos los ajustes al máximo (límite de emergencia sin cambios). Al cambiar cualquier opción se pasa a Personalizado.",
                "Faible = uniquement les changements de voie doux, le reste désactivé ; Moyen = tout activé avec les valeurs recommandées ; Élevé = tout activé avec tous les réglages au maximum (limite d'urgence inchangée). Modifier un réglage passe en Personnalisé.",
                "Niedrig = nur sanfte Spurwechsel, sonst alles aus; Mittel = alles an mit empfohlenen Werten; Hoch = alles an mit allen Einstellungen auf Maximum (Notfall-Limit unverändert). Eine manuelle Änderung wechselt zu Benutzerdefiniert.",
                "Низкий = только плавная смена полосы, остальное выключено; Средний = всё включено с рекомендуемыми значениями; Высокий = всё включено, все настройки на максимум (огр. скорости скорой без изменений). Ручная правка переключает в «Свой».",
                "低=滑らかな車線変更のみ、他はオフ。中=すべてオン、推奨値。高=すべてオン、調整可能な項目を最大に（緊急車の速度制限は変更せず）。項目を手動変更すると「カスタム」へ切り替わります。",
                "Matala = vain pehmeät kaistanvaihdot, muu pois päältä; Keski = kaikki päällä suositusarvoilla; Korkea = kaikki päällä ja kaikki säädöt maksimissa (hätäajoneuvojen nopeusrajoitus ennallaan). Yksittäisen asetuksen muokkaus vaihtaa tilaan Mukautettu.",
                "低=只開平滑變道、其餘全部關閉；中=全部開啟、所有值為推薦；高=全部開啟、可調項全部拉滿（應急限速不變）。手動改任一開關會變為「自訂」。");
            Add("perfCustom", "自定义", "Custom",
                "Personalizado", "Personnalisé", "Benutzerdefiniert", "Свой", "カスタム", "Mukautettu", "自訂");
            Add("perfLow", "低（性能优先）", "Low (performance first)",
                "Bajo (prioridad al rendimiento)", "Faible (performance prioritaire)", "Niedrig (Leistung zuerst)",
                "Низкий (производительность прежде всего)", "低（パフォーマンス優先）", "Matala (suorituskyky edellä)",
                "低（效能優先）");
            Add("perfMedium", "中（推荐）", "Medium (recommended)",
                "Medio (recomendado)", "Moyen (recommandé)", "Mittel (empfohlen)",
                "Средний (рекомендуется)", "中（推奨）", "Keskitaso (suositus)", "中（推薦）");
            Add("perfHigh", "高（完整效果）", "High (full effects)",
                "Alto (efectos completos)", "Élevé (effets complets)", "Hoch (volle Effekte)",
                "Высокий (все эффекты)", "高（全効果）", "Korkea (kaikki tehosteet)", "高（完整效果）");
            Add("headingLow", "低", "Low",
                "Bajo", "Bas", "Niedrig", "Низкая", "低", "Matala", "低");
            Add("headingMed", "中（推荐）", "Medium (recommended)",
                "Medio (recomendado)", "Moyen (recommandé)", "Mittel (empfohlen)", "Средняя (рекомендуется)", "中（推奨）", "Keskitaso (suositus)", "中（推薦）");
            Add("headingHigh", "高", "High",
                "Alto", "Élevé", "Hoch", "Высокая", "高", "Korkea", "高");
            Add("heavyMergeLabel",
                "大车与挂车并线", "Truck & trailer merging",
                "Fusión de camiones y remolques", "Insertion des camions et remorques", "Einordnen von LKW und Anhängern",
                "Перестроение грузовиков и прицепов", "大型車・トレーラーの車線変更", "Kuorma-autojen ja perävaunujen kaistanvaihto",
                "大車與掛車並線");
            Add("heavyOff", "关闭（同小车）", "Off (same as cars)",
                "Desactivado (como los coches)", "Désactivé (comme les voitures)", "Aus (wie Pkw)",
                "Выкл. (как у легковых)", "オフ（乗用車と同じ）", "Pois (kuten autot)",
                "關閉（同小車）");
            Add("heavyLow", "低", "Low",
                "Bajo", "Bas", "Niedrig", "Низкая", "低", "Matala", "低");
            Add("heavyMed", "中（推荐）", "Medium (recommended)",
                "Medio (recomendado)", "Moyen (recommandé)", "Mittel (empfohlen)", "Средняя (рекомендуется)", "中（推奨）", "Keskitaso (suositus)", "中（推薦）");
            Add("heavyHigh", "高", "High",
                "Alto", "Élevé", "Hoch", "Высокая", "高", "Korkea", "高");
            Add("exportBundleBtn",
                "一键导出诊断包到桌面", "Export diagnostics to Desktop",
                "Exportar diagnóstico al escritorio", "Exporter le diagnostic sur le Bureau", "Diagnose auf Desktop exportieren",
                "Экспорт диагностики на рабочий стол", "診断パックをデスクトップへ書き出し", "Vie diagnoositiedot työpöydälle",
                "一鍵匯出診斷包到桌面");
            Add("ttExportBundle",
                "把所有已开启的日志、车辆参数和设置打包到桌面的文件夹，可直接压缩后发给作者排查问题，未开启的日志不会导出",
                "Packs all enabled logs, vehicle parameters and settings into a Desktop folder you can zip and send for troubleshooting, disabled logs are skipped",
                "Empaqueta todos los registros activados, parámetros de vehículos y ajustes en una carpeta del escritorio que puedes comprimir y enviar, los registros desactivados se omiten",
                "Regroupe tous les journaux activés, paramètres des véhicules et réglages dans un dossier du Bureau à compresser et envoyer, les journaux désactivés sont ignorés",
                "Packt alle aktivierten Protokolle, Fahrzeugparameter und Einstellungen in einen Desktop-Ordner zum Zippen und Senden, deaktivierte Protokolle werden übersprungen",
                "Собирает все включённые журналы, параметры транспорта и настройки в папку на рабочем столе для отправки, отключённые журналы не включаются",
                "有効なログ、車両パラメータ、設定をデスクトップのフォルダにまとめ、圧縮して送信できます。無効なログは含まれません",
                "Pakkaa kaikki käytössä olevat lokit, ajoneuvoparametrit ja asetukset työpöydälle kansioon lähetettäväksi, poissuljetut lokit ohitetaan",
                "把所有已開啟的日誌、車輛參數和設定打包到桌面的資料夾，可直接壓縮後發給作者排查問題，未開啟的日誌不會匯出");
            Add("diagBundleFolder",
                "RVM诊断包", "RVM Diagnostics",
                "RVM Diagnóstico", "RVM Diagnostic", "RVM Diagnose",
                "RVM Диагностика", "RVM 診断パック", "RVM Diagnostiikka",
                "RVM診斷包");
            // v1.2.0: export confirmation. Export only after the player confirms;
            // the bundle is a small recent sample and no folder window opens.
            Add("exportBundleTitle",
                "导出诊断包到桌面？", "Export diagnostics to Desktop?",
                "¿Exportar diagnóstico al escritorio?", "Exporter le diagnostic sur le Bureau ?", "Diagnose auf Desktop exportieren?",
                "Экспортировать диагностику на рабочий стол?", "診断パックをデスクトップへ書き出しますか？", "Vie diagnoositiedot työpöydälle?",
                "匯出診斷包到桌面？");
            Add("exportBundleMsg",
                "会在桌面生成一个文件夹，只包含最近的日志样本和车辆参数（很小，不会卡）。不打开文件夹窗口，也不删除任何文件。确定继续吗？",
                "Creates a small folder on your Desktop with a recent log sample and vehicle settings (no lag). No folder window opens and nothing is deleted. Continue?",
                "Crea una carpeta pequeña en el escritorio con una muestra reciente de registros y ajustes de vehículos (sin retrasos). No se abre ninguna ventana ni se borra nada. ¿Continuar?",
                "Crée un petit dossier sur le Bureau avec un récent échantillon de journaux et les réglages des véhicules (sans ralentissement). Aucune fenêtre ne s'ouvre et rien n'est supprimé. Continuer ?",
                "Erstellt einen kleinen Ordner auf dem Desktop mit einem aktuellen Protokollausschnitt und Fahrzeugeinstellungen (keine Verzögerung). Es öffnet sich kein Fenster und nichts wird gelöscht. Fortfahren?",
                "Создаёт небольшую папку на рабочем столе с последней выборкой журналов и настройками транспорта (без задержек). Окно не открывается, файлы не удаляются. Продолжить?",
                "デスクトップに小さなフォルダーを作成し、最近のログ抜粋と車両設定を保存します（重くありません）。フォルダーは開かず、削除もしません。続けますか？",
                "Luo työpöydälle pienen kansion, jossa on tuore lokiotos ja ajoneuvoasetukset (ei hitautta). Kansiota ei avata eikä mitään poisteta. Jatketaanko?",
                "會在桌面產生一個小資料夾，只包含最近的日誌樣本和車輛參數（很小、不會卡）。不開啟資料夾視窗，也不刪除任何檔案。確定繼續嗎？");
            // v1.2.0: greyed-out parameter explanation + type-specific hints.
            // All are tooltips (tt...), so sentence stops are stripped centrally.
            Add("ttParamInvalid",
                "该参数对此类车辆无效，因此显示为灰色且不可调整，不影响车辆本身的数值",
                "This parameter has no effect on this vehicle type, so it is greyed out and locked; the stored value is left untouched",
                "Este parámetro no afecta a este tipo de vehículo, por eso aparece en gris y bloqueado; el valor guardado no cambia",
                "Ce paramètre n'a aucun effet sur ce type de véhicule : il est grisé et verrouillé, la valeur enregistrée reste inchangée",
                "Dieser Parameter wirkt bei diesem Fahrzeugtyp nicht, deshalb ist er ausgegraut und gesperrt; der gespeicherte Wert bleibt erhalten",
                "Этот параметр не влияет на данный тип транспорта, поэтому он серый и заблокирован; сохранённое значение не меняется",
                "このパラメータはこの車種には効果がないため、灰色で調整不可です。保存された値はそのままです",
                "Tällä parametrilla ei ole vaikutusta tähän ajoneuvotyyppiin, joten se on harmaana ja lukittu; tallennettu arvo säilyy",
                "該參數對此類車輛無效，因此顯示為灰色且不可調整，不影響車輛本身的數值");
            Add("ttTipCruiseSpeed",
                "飞行器的巡航速度，单位跟随设置选择，数值越大飞得越快",
                "Cruising speed for aircraft, in the unit chosen in settings; higher means faster flight",
                "Velocidad de crucero para aeronaves, en la unidad elegida en ajustes; más alto = vuela más rápido",
                "Vitesse de croisière pour les aéronefs, dans l'unité choisie; plus élevé = vol plus rapide",
                "Reisegeschwindigkeit für Flugzeuge, in der gewählten Einheit; höher = schnellerer Flug",
                "Крейсерская скорость для воздушного транспорта в выбранных единицах; больше = быстрее полёт",
                "航空機の巡航速度、設定の単位に従います。大きいほど速く飛びます",
                "Lentokoneen matkanopeus valitussa yksikössä; suurempi = nopeampi lento",
                "飛行器的巡航速度，單位跟隨設定選擇，數值越大飛得越快");
            Add("ttTipSailSpeed",
                "船只的航行速度，单位跟随设置选择，数值越大航行越快",
                "Sailing speed for ships, in the unit chosen in settings; higher means faster sailing",
                "Velocidad de navegación de barcos, en la unidad elegida; más alto = navega más rápido",
                "Vitesse de navigation des navires, dans l'unité choisie; plus élevé = navigation plus rapide",
                "Fahrgeschwindigkeit für Schiffe, in der gewählten Einheit; höher = schneller Fahrt",
                "Скорость хода судов в выбранных единицах; больше = быстрее ход",
                "船舶の航行速度、設定の単位に従います。大きいほど速く航行します",
                "Laivan purjehdusnopeus valitussa yksikössä; suurempi = nopeampi purjehdus",
                "船隻的航行速度，單位跟隨設定選擇，數值越大航行越快");
            Add("ttTipClimbAccel",
                "飞行器的爬升加速度，数值越大起飞和爬升越迅速",
                "Climb acceleration for aircraft; higher means quicker takeoff and climbing",
                "Aceleración de ascenso de aeronaves; más alto = despegue y ascenso más rápidos",
                "Accélération de montée des aéronefs; plus élevé = décollage et montée plus rapides",
                "Steigbeschleunigung für Flugzeuge; höher = schnellerer Start und Aufstieg",
                "Ускорение набора высоты для авиации; больше = быстрее взлёт и подъём",
                "航空機の上昇加速度、大きいほど離陸と上昇が速くなります",
                "Lentokoneen nousukiihtyvyys; suurempi = nopeampi lentoonlähtö ja nousu",
                "飛行器的爬升加速度，數值越大起飛和爬升越迅速");
            Add("ttTipTractionAccel",
                "轨道车辆的牵引加速度，数值越大起步牵引越有力",
                "Traction acceleration for rail vehicles; higher means a stronger start and pull",
                "Aceleración de tracción de vehículos ferroviarios; más alto = arranque más potente",
                "Accélération de traction des véhicules ferroviaires; plus élevé = démarrage plus puissant",
                "Antriebsbeschleunigung für Schienenfahrzeuge; höher = kräftigerer Anlauf",
                "Тяговое ускорение рельсового транспорта; больше = мощнее разгон",
                "鉄道車両の牽引加速度、大きいほど発進が力強くなります",
                "Kiskoitujen ajoneuvojen vetokiihtyvyys; suurempi = voimakkaampi lähtö",
                "軌道車輛的牽引加速度，數值越大起步牽引越有力");
            Add("ttTipApproachBrake",
                "飞行器的进近减速度，数值越大降落减速越明显",
                "Approach braking for aircraft; higher means stronger deceleration on landing",
                "Frenado de aproximación de aeronaves; más alto = desaceleración más fuerte al aterrizar",
                "Freinage d'approche des aéronefs; plus élevé = décélération plus forte à l'atterrissage",
                "Anhalteverzögerung bei Flugzeugen; höher = stärkere Verzögerung bei der Landung",
                "Торможение при заходе на посадку; больше = сильнее замедление при посадке",
                "航空機の進入減速度、大きいほど着陸時の減速が強くなります",
                "Lentokoneen lähestymisjarrutus; suurempi = voimakkaampi hidastus laskeutuessa",
                "飛行器的進近減速度，數值越大降落減速越明顯");
            Add("ttTipTurnResponse",
                "轨道车辆的转向响应，数值越大转向越灵敏",
                "Steering response for rail vehicles; higher means more responsive turning",
                "Respuesta de dirección de vehículos ferroviarios; más alto = giro más sensible",
                "Réponse de direction des véhicules ferroviaires; plus élevé = virage plus réactif",
                "Lenkansprechen für Schienenfahrzeuge; höher = reaktionsschnellere Kurven",
                "Управляемость рельсового транспорта; больше = отзывчивее поворот",
                "鉄道車両の转向応答、大きいほど旋回が鋭くなります",
                "Kiskoitujen ajoneuvojen ohjausvaste; suurempi = herkempi kääntyminen",
                "軌道車輛的轉向響應，數值越大轉向越靈敏");
            Add("ttTipRoll",
                "飞行器或船只转弯时的横滚倾斜幅度",
                "Roll tilt when aircraft or ships turn",
                "Inclinación de alabeo al girar aeronaves o barcos",
                "Inclinaison de roulis lors des virages d'aéronefs ou de navires",
                "Roll-Neigung bei Kurven von Flugzeugen oder Schiffen",
                "Крен при повороте воздушного или водного транспорта",
                "航空機や船舶が旋回する際の横傾斜の大きさ",
                "Lentokoneen tai laivan kallistus käännyttäessä",
                "飛行器或船隻轉彎時的橫滾傾斜幅度");
            Add("ttTipPitch",
                "飞行器或船只加减速时的俯仰倾斜幅度",
                "Pitch tilt when aircraft or ships accelerate or brake",
                "Inclinación de cabeceo al acelerar o frenar aeronaves o barcos",
                "Inclinaison de tangage à l'accélération ou au freinage d'aéronefs ou de navires",
                "Nick-Neigung bei Beschleunigung oder Bremsung von Flugzeugen oder Schiffen",
                "Дифферент при разгоне или торможении воздушного или водного транспорта",
                "航空機や船舶が加減速する際の縦傾斜の大きさ",
                "Lentokoneen tai laivan nyökkäys kiihdytettäessä tai jarrutettaessa",
                "飛行器或船隻加減速時的俯仰傾斜幅度");
            Add("applyPresetsBtn",
                "套用新预设到全部车辆", "Apply new presets to all vehicles",
                "Aplicar nuevos ajustes a todos los vehículos", "Appliquer les nouveaux réglages à tous les véhicules",
                "Neue Voreinstellungen auf alle Fahrzeuge anwenden",
                "Применить новые настройки ко всем транспортным средствам",
                "新しいプリセットを全車両に適用", "Uudet asetukset kaikkiin ajoneuvoihin",
                "套用新預設到全部車輛");
            Add("ttApplyPresets",
                "用 v1.0.16 的新默认参数覆盖所有车辆的当前参数（加速/刹车减半、火车与轨道车更平缓、应急车更快、大车更慢）。会清掉你手动改过的每车参数，请谨慎使用。",
                "Overwrite every vehicle's current parameters with the v1.0.16 defaults (halved accel/braking, gentler trains/rail, faster emergency, slower heavy trucks). This DISCARDS any per-vehicle values you tuned by hand — use with care.",
                "Sobrescribe los parámetros de todos los vehículos con los valores por defecto v1.0.16 (aceleración/frenado a la mitad, trenes más suaves, emergencias más rápidas, camiones más lentos). Descarta los valores que ajustaste a mano.",
                "Remplace les paramètres de tous les véhicules par les valeurs par défaut v1.0.16 (accélération/freinage divisés par deux, trains plus doux, urgences plus rapides, camions plus lents). Efface vos réglages manuels.",
                "Überschreibt alle Fahrzeugparameter mit den v1.0.16-Standardwerten (Beschleunigung/Bremsung halbiert, sanftere Züge, schnellere Einsatzfahrzeuge, langsamere LKW). Manuelle Einstellungen gehen verloren.",
                "Перезаписывает параметры всех транспортных средств значениями v1.0.16 (ускорение/торможение вдвое мягче, поезда плавнее, экстренные быстрее, грузовики медленнее). Ручные настройки исчезнут.",
                "すべての車両のパラメータを v1.0.16 の既定値で上書きします（加速・ブレーキ半減、鉄道車両はより緩やか、緊急車は高速、大型車は低速）。手動調整は失われます。",
                "Ylikirjoittaa kaikkien ajoneuvojen parametrit v1.0.16-oletuksilla (kiihtyvyys/jarrutus puolittettu, junat pehmeämpiä, hätäajoneuvot nopeampia, kuorma-autot hitaampia). Käsin säädetyt arvot menetetään.",
                "以 v1.0.16 的新預設覆蓋所有車輛的當前參數（加速/煞車減半、火車與軌道車更平緩、應急車更快、大車更慢）。會清除你手動改過的每車參數，請謹慎使用。");
            Add("emergencyPctLabel",
                "应急车超速 (% 限速)", "Emergency over-limit (%)",
                "Exceso de velocidad de emergencia (%)", "Dépassement véhicules d'urgence (%)", "Überschreitung Einsatzfahrzeuge (%)",
                "Превышение скорости экстренных (%)", "緊急車の速度超過 (%)", "Hätäajoneuvojen ylinopeus (%)",
                "應急車超速 (% 限速)");
            Add("diagCheck",
                "诊断日志", "Diagnostic log",
                "Registro de diagnóstico", "Journal de diagnostic", "Diagnose-Protokoll",
                "Журнал диагностики", "診断ログ", "Diagnostiikkaloki",
                "診斷日誌");
            Add("langLabel",
                "界面语言", "Interface language",
                "Idioma de interfaz", "Langue d'interface", "Interface-Sprache",
                "Язык интерфейса", "インターフェース言語", "Käyttöliittymän kieli",
                "介面語言");
            Add("langAuto",
                "跟随游戏语言", "Follow game language",
                "Seguir el idioma del juego", "Suivre la langue du jeu", "Spielsprache folgen",
                "По языку игры", "ゲームの言語に従う", "Seuraa pelin kieltä",
                "跟隨遊戲語言");
            Add("resetBtn",
                "恢复默认设置", "Reset to defaults",
                "Restablecer valores", "Réinitialiser", "Zurücksetzen",
                "По умолчанию", "初期値に戻す", "Palauta oletukset",
                "恢復預設設定");

            Add("ttPath",
                "开启后，车辆变道将使用更长的道路距离缓慢靠入相邻车道，过程更加平缓。关闭则恢复原版较急促的变道行为。",
                "When enabled, vehicles merge into adjacent lanes over a longer, gentler distance. Disable to restore the vanilla, snappier merge behaviour.",
                "Al activar, los vehículos se incorporan en una distancia más larga y suave. Desactivar restaura el comportamiento original.",
                "Activé, les véhicules s'insèrent sur une distance plus longue et souple. Désactivé, comportement original.",
                "An: Fahrzeuge wechseln über längere, sanftere Strecke. Aus: Originalverhalten.",
                "Вкл: машины меняют полосу плавно на большем расстоянии. Выкл: оригинальное поведение.",
                "オン：車線変更がより長い距離で滑らかになります。オフ：標準の動作。",
                "Päällä: autot vaihtavat kaistaa pidemmän, pehmeämmän matkan yli. Pois: alkuperäinen toiminta.",
                "開啟後，車輛變道將使用更長的道路距離緩慢靠入相鄰車道，過程更為平緩。關閉則恢復原版較急促的變道行為。");
            Add("ttYield",
                "开启后，前方有车辆切入本车道时，本车将提前减速以保持安全距离，减少模型重叠。关闭则恢复原版行为（仅当两车几乎平行时才减速）。",
                "When enabled, your vehicle brakes early when a car ahead angles into your lane, maintaining a safe gap and reducing model overlap. Disable for vanilla behaviour.",
                "Al activar, frenas antes cuando un coche se incorpora a tu carril, manteniendo distancia. Desactivar: comportamiento original.",
                "Activé, vous freinez tôt quand une voiture s'insère dans votre voie. Désactivé: comportement original.",
                "An: du bremst früh, wenn ein Auto in deine Spur schneidet. Aus: Originalverhalten.",
                "Вкл: вы тормозите раньше, когда машина спереди врезается в вашу полосу. Выкл: оригинал.",
                "オン：前の車が切入してくると早めに減速し、安全距離を保ちます。オフ：標準の動作。",
                "Päällä: jarrutat ajoissa, kun edellä ajava auto leikkaa kaistallesi. Pois: alkuperäinen toiminta.",
                "開啟後，前方有車輛切入本車道時，本車將提前減速以保持安全距離，減少模型重疊。關閉則恢復原版行為（僅當兩車幾乎平行時才減速）。");
            Add("ttFactor",
                "控制变道占用道路长度的倍数。数值越高，变道越缓慢柔和，但占用道路越长；数值越低，越接近原版。推荐值为 3。",
                "Multiplier for the road distance used during a lane change. Higher: slower, gentler merges but more road used. Lower: closer to vanilla. Recommended: 3.",
                "Multiplicador de la distancia de cambio. Más alto: más lento y suave. Más bajo: más original. Recomendado: 3.",
                "Multiplicateur de distance. Plus haut: plus lent et souple. Plus bas: plus original. Recommandé: 3.",
                "Multiplikator der Strecke. Höher: langsamer und sanfter. Niedriger: näher am Original. Empfohlen: 3.",
                "Множитель длины. Выше: медленнее и плавнее. Ниже: ближе к оригиналу. Рекомендуется: 3.",
                "車線変更距離の倍率。高い:遅く滑らか。低い:標準寄り。推奨:3。",
                "Kaistanvaihtomatkan kerroin. Suurempi: hitaampi ja pehmeämpi. Pienempi: alkuperäisempi. Suositus: 3.",
                "控制變道佔用道路長度的倍數。數值越高，變道越緩慢柔和，但佔用道路越長；數值越低，越接近原版。推薦值為 3。");
            Add("ttEmergency",
                "开启后，当警车、救护车、消防车等应急车辆鸣笛通过时，前方车辆会平缓地减速并向路边靠行让出通道，车头随之自然偏转。关闭则恢复原版行为（应急车会卡在车流中）。",
                "When enabled, cars ahead gently slow down and pull to the kerb as police, ambulances or fire trucks approach with sirens, steering naturally out of the way. Disable to restore vanilla behaviour.",
                "Al activar, los coches reducen la velocidad y se apartan hacia el bordillo cuando se acercan coches de policía, ambulancias o bomberos con sirenas.",
                "Activé, les véhicules ralentissent et se rangent sur le bas-côté à l'approche de polices, ambulances ou pompiers avec sirène.",
                "An: Fahrzeuge bremsen und weichen zur Seite, wenn Polizei, Krankenwagen oder Feuerwehr mit Sirene nahen.",
                "Вкл: машины замедляются и смещаются к обочине при приближении полиции, скорой или пожарных с сиреной.",
                "オン：警察車両・救急車・消防車がサイレンを鳴らして接近すると、前方車が減速して路肩へ寄ります。",
                "Päällä: autot hidastavat ja siirtyvät reunaa kohti poliisin, ambulanssin tai paloauton lähestyessä sireeni päällä.",
                "開啟後，當警車、救護車、消防車等緊急車輛鳴笛通過時，前方車輛會平緩地減速並向路邊靠行讓出通道，車頭隨之自然偏轉。關閉則恢復原版行為。");
            Add("uuiTooltip",
                "点击打开/关闭真实车辆运动的设置面板。",
                "Click to open/close the Realistic Vehicle Motion settings panel.",
                "Haz clic para abrir/cerrar el panel de ajustes.",
                "Cliquez pour ouvrir/fermer le panneau de réglages.",
                "Klicken zum Öffnen/Schließen des Einstellungsfensters.",
                "Нажмите, чтобы открыть/закрыть панель настроек.",
                "設定パネルを開く/閉じる。",
                "Avaa/sulje asetuspaneeli.",
                "點擊開啟/關閉真實車輛運動的設定面板。");
            Add("panelTitle",
                "真实车辆运动 · 设置",
                "Realistic Vehicle Motion · Settings",
                "Realistic Vehicle Motion · Ajustes",
                "Realistic Vehicle Motion · Réglages",
                "Realistic Vehicle Motion · Einstellungen",
                "Realistic Vehicle Motion · Настройки",
                "Realistic Vehicle Motion · 設定",
                "Realistic Vehicle Motion · Asetukset",
                "真實車輛運動 · 設定");
            Add("statusOn",
                "已启用", "Enabled", "Activado", "Activé", "Aktiviert", "Включён", "有効", "Käytössä", "已啟用");
            Add("statusOff",
                "已关闭", "Disabled", "Desactivado", "Désactivé", "Deaktiviert", "Отключён", "無効", "Ei käytössä", "已關閉");
            Add("statusHint",
                "模组功能运行状态", "Mod feature status", "Estado de las funciones", "État des fonctions", "Status der Funktionen", "Состояние функций", "機能の状態", "Toimintojen tila", "模組功能運行狀態");
            Add("viewNotes",
                "查看更新说明", "View changelog",
                "Ver registro de cambios", "Voir le journal des modifications", "Änderungen anzeigen",
                "Показать список изменений", "更新履歴を見る", "Näytä muutokset",
                "檢視更新說明");
            Add("closeHint",
                "按 F6 打开 / 关闭本面板", "Press F6 to open / close this panel",
                "Pulsa F6 para abrir/cerrar", "Appuyez sur F6 pour ouvrir/fermer", "F6 öffnet/schließt dieses Fenster",
                "F6 открывает/закрывает панель", "F6 でパネルを開閉", "F6 avaa/sulkee paneelin",
                "按 F6 開啟 / 關閉本面板");
            Add("ttHeading",
                "开启后，仅在约 60 km/h 以上的高速路段生效，车头转向更加轻柔，模拟轻打方向盘的自然手感。城市道路、小路口转弯和静止排队均保持原版车头角度。",
                "When enabled, only active on highways above ~60 km/h, the vehicle nose rotates more gently, simulating light steering input. City streets, small junction turns and queued cars keep the vanilla heading.",
                "Al activar, solo activo en autopistas por encima de ~60 km/h, la dirección gira más suave. Las calles, los giros pequeños en cruces y los coches detenidos conservan la orientación original.",
                "Activé, uniquement sur autoroute au-dessus de ~60 km/h, le nez tourne plus souplement. Les rues, les petits virages en intersection et les files à l’arrêt gardent l’orientation d’origine.",
                "An: nur auf Autobahnen ab ~60 km/h aktiv, die Nase dreht sanfter. Straßen, kleine Kreuzungskurven und stehende Autos behalten die Originalausrichtung.",
                "Вкл: только на трассе выше ~60 км/ч, нос поворачивается плавнее. Городские улицы, небольшие повороты на перекрёстках и стоящие авто сохраняют оригинальный угол.",
                "オン：時速約60km/h以上の高速道路でのみ作動し、車頭の回転が滑らかに。市街地・小さな交差点の曲がり角・停車中は標準の車頭角度のまま。",
                "Päällä: vain yli ~60 km/h maanteillä, keula kääntyy pehmeämmin. Kadut, pienet risteykset ja seisovat autot säilyttävät alkuperäisen suunnan.",
                "開啟後，僅在約 60 km/h 以上的高速路段生效，車頭轉向更為輕柔，模擬輕打方向盤的自然手感。城市道路、小路口轉彎和靜止排隊均保持原版車頭角度。");
            Add("ttHeadingLevel",
                "调节车头平滑的强度。低：效果轻微；中：自然平衡（推荐）；高：效果显著。仅在约 60 km/h 以上的高速路段生效。",
                "Heading smoothing intensity. Low: subtle; Medium: balanced (recommended); High: pronounced. Only active above ~60 km/h on highways.",
                "Intensidad. Bajo: sutil; Medio: equilibrado (recomendado); Alto: pronunciado. Solo activo en autopistas por encima de ~60 km/h.",
                "Intensité. Bas: subtil; Moyen: équilibré (recommandé); Élevé: prononcé. Uniquement actif sur autoroute au-dessus de ~60 km/h.",
                "Intensität. Niedrig: dezent; Mittel: ausgewogen (empfohlen); Hoch: deutlich. Nur auf Autobahnen ab ~60 km/h aktiv.",
                "Сила. Низкая: слабо; Средняя: сбалансировано (рекомендуется); Высокая: заметно. Только на трассе выше ~60 км/ч.",
                "強さ。低:控えめ；中:バランス（推奨）；高:顕著。時速約60km/h以上の高速道路でのみ作動。",
                "Voimakkuus. Matala: hienovarainen; Keskitaso: tasapainoinen (suositus); Korkea: selkeä. Vain yli ~60 km/h maanteillä.",
                "調節車頭平滑的強度。低：效果輕微；中：自然平衡（推薦）；高：效果顯著。僅在約 60 km/h 以上的高速路段生效。");
            Add("ttHeavyMerge",
                "控制带挂车卡车与拖车的并线保守程度。关闭：同小车；低/中/高：越高档并线越舒缓、挂车摆动越小。所有档位都不比原版更急。默认中。",
                "How conservatively trucks with trailers change lanes. Off: same as cars; Low/Med/High: gentler merges and less trailer sway at higher levels. No level is more abrupt than vanilla. Default medium.",
                "Qué tan conservador es el cambio de carril de camiones con remolque. Desactivado: igual que los coches; Bajo/Medio/Alto: más suave. Ninguno más brusco que el original.",
                "Degré de prudence des camions avec remorque lors d’un changement de voie. Désactivé: comme les voitures; Bas/Moyen/Haut: plus doux. Jamais plus brusque que l’original.",
                "Wie vorsichtig LKW mit Anhänger einordnen. Aus: wie Pkw; Niedrig/Mittel/Hoch: sanfter. Keine Stufe abrupter als das Original.",
                "Насколько осторожны грузовики с прицепом при перестроении. Выкл.: как легковые; Низкая/Средняя/Высокая: мягче. Ни одна не резче оригинала.",
                "トレーラー付きトラックの車線変更の慎重さ。オフ：乗用車と同じ；低/中/高：ほど穏やか。どの段階も純正より急ではありません。",
                "Kuorma-autojen perävaunujen kaistanvaihdon varovaisuus. Pois: kuten autot; Matala/Keski/Korkea: pehmeämpi. Mikään ei ole alkuperäistä jyrkempi.",
                "控制掛車貨車與拖車的並線保守程度。關閉：同小車；低/中/高：越高檔越舒緩、掛車擺動越小。所有檔位都不比原版更急。默認中。");
            Add("ttEmergencyPct",
                "应急车（拉警报时）的最高速度 = 道路限速的百分比。100% 严格遵守限速，125% 允许超出 25%（默认），高速同样按此比例计算。装有 TM:PE 时按其车道限速计算。",
                "Top speed of responding emergency vehicles = a percentage of the road limit. 100% obeys the limit; 125% allows 25% over (default). Motorways use the same ratio. With TM:PE installed its lane limit is used.",
                "Velocidad máxima de emergencia = porcentaje del límite. 100% respeta el límite; 125% permite 25% más (predeterminado). Autopistas usan la misma proporción.",
                "Vitesse max des urgences = pourcentage de la limite. 100% respecte la limite; 125% autorise 25% de plus (par défaut). Autoroutes: même rapport.",
                "Höchstgeschwindigkeit Einsatzfahrzeuge = Prozentsatz der Straßengrenze. 100% hält sich daran; 125% erlaubt 25% mehr (Standard). Autobahnen gleicher Faktor.",
                "Максимальная скорость экстренных = процент от ограничения дороги. 100% соблюдает лимит; 125% допускает +25% (по умолчанию). Для магистралей тот же коэффициент.",
                "緊急車の最高速度＝道路制限速度の割合。100%は制限厳守、125%は25%超過を許可（既定）。高速道路も同じ割合。TM:PE 使用時はその車線制限を採用。",
                "Hätäajoneuvojen huippunopeus = prosenttia tieyksiköstä. 100% noudattaa rajoitusta; 125% sallii 25% yli (oletus). Moottoritie samalla suhteella.",
                "應急車最高速度 = 道路限速的百分比。100% 嚴格遵守，125% 允許超出 25%（默認），高速同理。裝有 TM:PE 時按其車道限速計算。");
            Add("reactionCheck",
                "司机反应时间", "Driver reaction time",
                "Tiempo de reacción del conductor", "Temps de réaction du conducteur", "Reaktionszeit des Fahrers",
                "Время реакции водителя", "運転手の反応時間", "Kuljettajan reaktioaika",
                "司機反應時間");
            Add("ttReaction",
                "红灯变绿或前车起步时，每辆车按各自随机延迟后再起步，不再所有车同时冲出。应急车延迟更短。关闭则恢复原版同步起步。",
                "When a light turns green or the queue moves, each driver waits its own random delay instead of every car starting at once. Responders get a shorter delay. Off restores vanilla behaviour.",
                "Al ponerse en verde o avanzar la cola, cada conductor espera un retardo aleatorio distinto. Los vehículos de emergencia esperan menos. Desactivado: comportamiento original.",
                "Au feu vert ou au redémarrage de la file, chaque conducteur attend un délai aléatoire différent. Les urgences attendent moins. Désactivé : comportement d'origine.",
                "Bei Grün oder wenn die Schlange anfährt, wartet jeder Fahrer eine eigene zufällige Zeit. Einsatzfahrzeuge haben eine kürzere. Aus: Originalverhalten.",
                "При зелёном сигнале или движении очереди каждый водитель ждёт свою случайную задержку. Экстренные машины ждут меньше. Выкл. — как в оригинале.",
                "信号が青になったり前列が動いたりすると、車ごとにランダムな時間を待ってから発進します。緊急車は短め。オフなら本来の同時発進に戻ります。",
                "Kun liikennevalo vaihtuu vihreäksi tai jono liikkuu, jokainen kuljettaja odottaa oman satunnaisen viiveensä. Hätäajoneuvot odottavat vähemmän. Pois: alkuperäinen käytös.",
                "紅燈轉綠或前車起步時，每輛車依各自隨機延遲後再起步，不再所有車同時衝出。應急車延遲更短。關閉則恢復原版同步起步。");
            Add("reactionLabel",
                "最长反应时间 (秒)", "Max reaction time (s)",
                "Tiempo máximo de reacción (s)", "Temps de réaction max (s)", "Max. Reaktionszeit (s)",
                "Макс. время реакции (с)", "最長反応時間 (秒)", "Suurin reaktioaika (s)",
                "最長反應時間 (秒)");
            Add("ttReactionMax",
                "每辆车在 0.2 秒到该上限之间获得固定的随机反应时间（每次起步略有浮动）。应急车固定在 0.1–0.55 秒。数值越大，车流起步越不整齐、越真实。",
                "Each driver gets a stable random delay between 0.2 s and this limit (with slight per-event variation). Responders use 0.1-0.55 s. A higher value makes starts less synchronised and more realistic.",
                "Cada conductor recibe un retardo aleatorio estable entre 0,2 s y este límite. Emergencia: 0,1-0,55 s. Un valor mayor hace los arranques menos sincronizados.",
                "Chaque conducteur reçoit un délai aléatoire stable entre 0,2 s et cette limite. Urgences : 0,1-0,55 s. Plus la valeur est haute, plus les départs sont désynchronisés.",
                "Jeder Fahrer erhält eine feste zufällige Verzögerung zwischen 0,2 s und diesem Limit. Einsatzfahrzeuge: 0,1-0,55 s. Höhere Werte = weniger synchronisierte Starts.",
                "Каждый водитель получает стабильную случайную задержку от 0,2 с до этого предела. Экстренные: 0,1-0,55 с. Чем выше значение, тем менее синхронно трогаются машины.",
                "各運転手は 0.2 秒からこの上限までの固定ランダム遅延を持ちます（毎回わずかに変動）。緊急車は 0.1〜0.55 秒。大きいほど発進がそろわず自然になります。",
                "Jokainen kuljettaja saa vakaan satunnaisen viiveen 0,2 s ja tämän ylärajan välillä. Hätäajoneuvot: 0,1-0,55 s. Suurempi arvo = epäsynkronisemmat lähdöt.",
                "每輛車在 0.2 秒到該上限之間獲得固定的隨機反應時間（每次起步略有浮動）。應急車固定 0.1–0.55 秒。數值越大，起步越不整齊、越真實。");
            Add("ttDiag",
                "开启后写入详细诊断日志，用于排查问题。日常游玩无需开启，会略微增加磁盘写入。",
                "Writes a detailed diagnostic log for troubleshooting. Not required for normal play; slightly increases disk writes.",
                "Escribe un registro detallado para diagnosticar. No necesario para uso diario.",
                "Écrit un journal détaillé pour le diagnostic. Inutile au quotidien.",
                "Schreibt ein detailliertes Protokoll zur Fehlersuche. Für den Alltag nicht nötig.",
                "Записывает подробный журнал для диагностики. Не нужен повседневно.",
                "トラブル調査用の詳細ログを書き出します。日常は不要。",
                "Kirjoittaa yksityiskohtaisen lokin vianmääritykseen. Ei tarvita arkeen.",
                "開啟後寫入詳細診斷日誌，用於排解問題。日常遊玩無需開啟，會略微增加磁碟寫入。");
            Add("positionExportCheck",
                "导出车辆位置（调试，默认关闭）",
                "Export vehicle positions (debug, off by default)",
                "Exportar posiciones de vehículos (depuración, desactivado)",
                "Exporter les positions des véhicules (débogage, désactivé)",
                "Fahrzeugpositionen exportieren (Debug, standardmäßig aus)",
                "Экспорт позиций транспорта (отладка, по умолчанию выкл.)",
                "車両位置を書き出す（デバッグ・初期値オフ）",
                "Vie ajoneuvojen sijainnit (vianmääritys, oletuksena pois)",
                "匯出車輛位置（偵錯，預設關閉）");
            Add("ttPositionExport",
                "调试功能，默认关闭。开启后每 3 秒遍历全部车辆并把位置、类型、速度、朝向写入 RealisticVehicleMotionPositions.csv。长时间开启会持续写盘并可能降低帧率，调试完请关闭。",
                "Debug feature, OFF by default. Every 3 seconds it walks all vehicles and writes position, type, speed and heading to RealisticVehicleMotionPositions.csv. Leaving it on keeps writing to disk and may lower FPS — turn it off when done.",
                "Función de depuración, desactivada por defecto. Cada 3 segundos recorre todos los vehículos y escribe posición, tipo, velocidad y rumbo en RealisticVehicleMotionPositions.csv. Dejarla activa sigue escribiendo en disco y puede bajar los FPS; desactívala al terminar.",
                "Fonction de débogage, désactivée par défaut. Toutes les 3 secondes, elle parcourt tous les véhicules et écrit position, type, vitesse et cap dans RealisticVehicleMotionPositions.csv. La laisser active écrit en continu sur le disque et peut réduire les FPS — désactivez-la après le test.",
                "Debug-Funktion, standardmäßig aus. Alle 3 Sekunden werden alle Fahrzeuge durchlaufen und Position, Typ, Geschwindigkeit und Richtung in RealisticVehicleMotionPositions.csv geschrieben. Dauerhaft aktiv schreibt sie weiter auf die Platte und kann die FPS senken — nach dem Test ausschalten.",
                "Функция отладки, по умолчанию выключена. Каждые 3 секунды перебирает все транспортные средства и записывает координаты, тип, скорость и курс в RealisticVehicleMotionPositions.csv. Постоянная работа непрерывно пишет на диск и может снизить FPS — выключите после проверки.",
                "デバッグ機能、初期値はオフ。3秒ごとに全車両を走査し、位置・種類・速度・向きを RealisticVehicleMotionPositions.csv に書き出します。長時間オンにするとディスク書き込みが続き、フレームレートが低下する可能性があります。確認後はオフにしてください。",
                "Vianmääritysominaisuus, oletuksena pois. Joka 3. sekundi se käy läpi kaikki ajoneuvot ja kirjoittaa sijainnin, tyypin, nopeuden ja suunnan tiedostoon RealisticVehicleMotionPositions.csv. Päällä pitäminen kirjoittaa jatkuvasti levylle ja voi laskea FPS:ää — sulje testin jälkeen.",
                "偵錯功能，預設關閉。每 3 秒遍歷全部車輛並把位置、類型、速度、朝向寫入 RealisticVehicleMotionPositions.csv。長時間開啟會持續寫入磁碟並可能降低幀率，測試完請關閉。");
            Add("logMaintenanceCheck",
                "定期维护日志（默认开启）",
                "Periodic log maintenance (on by default)",
                "Mantenimiento periódico de registros (activado por defecto)",
                "Entretien périodique des journaux (activé par défaut)",
                "Regelmäßige Protokollpflege (standardmäßig an)",
                "Регулярное обслуживание журналов (по умолчанию включено)",
                "ログの定期メンテナンス（初期値オン）",
                "Säännöllinen lokien huolto (oletuksena päällä)",
                "定期維護日誌（預設開啟）");
            Add("ttLogMaintenance",
                "开启时，调试日志会自动删除旧文件并按固定槽位循环，占用空间有上限。关闭后，日志再也不会被删除或覆盖，而是一直积累——仅供长时间测试、需要保留完整记录时使用，可能占用较多磁盘空间。此开关只影响调试日志，不影响存档或设置。",
                "When ON, debug logs automatically delete old files and rotate within fixed slots, keeping disk use bounded. Turn it OFF and logs are never deleted or overwritten — they just keep accumulating, for long-run testing when you need a complete record. This may use a lot of disk space. The switch only affects debug logs, never your save or settings.",
                "Cuando está activado, los registros de depuración eliminan archivos antiguos y rotan en espacios fijos, limitando el uso de disco. Al desactivarlo, los registros nunca se eliminan ni se sobrescriben: siguen acumulándose, para pruebas largas que requieran un registro completo. Puede ocupar mucho espacio. Solo afecta a los registros de depuración, nunca a la partida ni a los ajustes.",
                "Quand elle est activée, les journaux de débogage suppriment les anciens fichiers et tournent dans des emplacements fixes, gardant l'usage disque limité. Désactivez-la et les journaux ne sont jamais supprimés ni écrasés — ils ne font que s'accumuler, pour les tests de longue durée nécessitant un enregistrement complet. Cela peut occuper beaucoup d'espace. Ce réglage ne concerne que les journaux de débogage, jamais la sauvegarde ni les paramètres.",
                "Wenn aktiviert, löschen Debug-Protokolle alte Dateien und rotieren in festen Plätzen, sodass der Speicherbedarf begrenzt bleibt. Ausgeschaltet werden Protokolle nie gelöscht oder überschrieben — sie sammeln sich einfach an, für lange Tests mit vollständigem Verlauf. Das kann viel Speicherplatz belegen. Der Schalter betrifft nur Debug-Protokolle, nie Spielstand oder Einstellungen.",
                "При включении журналы отладки автоматически удаляют старые файлы и ротируются в фиксированных слотах, ограничивая использование диска. Выключите — и журналы никогда не удаляются и не перезаписываются, а просто накапливаются: для длительных тестов, когда нужен полный протокол. Это может занять много места на диске. Переключатель влияет только на журналы отладки, никогда на сохранение или настройки.",
                "オンにすると、デバッグログは古いファイルを自動削除し固定スロットでローテーションするため、ディスク使用量に上限があります。オフにすると、ログは一切削除・上書きされず、ただ蓄積し続けます——完全な記録が必要な長時間テスト向けです。ディスクを多く占有する場合があります。このスイッチはデバッグログのみに影響し、セーブや設定には影響しません。",
                "Kun päällä, vianmäärityslokit poistavat vanhat tiedostot ja kiertävät kiinteissä paikoissa, pitäen levynkäytön rajattuna. Kun pois, lokeja ei koskaan poisteta tai ylikirjoiteta — ne vain kertyvät, pitkäaikaistestaukseen jolloin tarvitset täydellisen tallenteen. Tämä voi käyttää paljon levytilaa. Vaihto vaikuttaa vain vianmäärityslokeihin, ei tallennukseen tai asetuksiin.",
                "開啟時，偵錯日誌會自動刪除舊檔案並以固定槽位循環，佔用空間有上限。關閉後，日誌再也不會被刪除或覆蓋，而是一直累積——僅供長時間測試、需要保留完整記錄時使用，可能佔用較多磁碟空間。此開關只影響偵錯日誌，不影響存檔或設定。");
            Add("speedUnitLabel",
                "速度单位", "Speed unit",
                "Unidad de velocidad", "Unité de vitesse", "Geschwindigkeitseinheit",
                "Единица скорости", "速度単位", "Nopeusyksikkö", "速度單位");
            Add("speedUnitLongKm",
                "公里/小时 (km/h)", "Kilometres per hour (km/h)",
                "Kilómetros por hora (km/h)", "Kilomètres par heure (km/h)", "Kilometer pro Stunde (km/h)",
                "Километры в час (км/ч)", "キロメートル毎時 (km/h)", "Kilometriä tunnissa (km/h)", "公里每小時 (km/h)");
            Add("speedUnitLongMph",
                "英里/小时 (mph)", "Miles per hour (mph)",
                "Millas por hora (mph)", "Miles par heure (mph)", "Meilen pro Stunde (mph)",
                "Мили в час (mph)", "マイル毎時 (mph)", "Mailia tunnissa (mph)", "英里每小時 (mph)");
            Add("speedUnitShortKm",
                "km/h", "km/h", "km/h", "km/h", "km/h", "km/h", "km/h", "km/h", "km/h");
            Add("speedUnitShortMph",
                "mph", "mph", "mph", "mph", "mph", "mph", "mph", "mph", "mph");
            Add("ttSpeedUnit",
                "只改变参数面板里速度的显示单位，不影响车辆数值、物理或补丁。切换后输入框的数字会换算，实际车速不变。",
                "Only changes how speed is displayed in the tuning panel. Vehicle values, physics and patches are untouched; the number is converted, the real speed is not.",
                "Solo cambia la unidad mostrada en el panel. Los valores, la física y los parches no cambian; se convierte el número, no la velocidad real.",
                "Change uniquement l'unité affichée dans le panneau. Valeurs, physique et correctifs inchangés : le nombre est converti, pas la vitesse réelle.",
                "Ändert nur die angezeigte Einheit im Parameterfenster. Werte, Physik und Patches bleiben gleich; nur die Zahl wird umgerechnet.",
                "Меняется только отображаемая единица в панели. Значения, физика и патчи не трогаются: преобразуется число, а не реальная скорость.",
                "パラメータ画面の表示単位だけを変えます。車両の数値・物理・パッチには影響せず、数字だけが換算されます。",
                "Muuttaa vain nopeuden näyttöyksikköä parametripaneelissa. Arvot, fysiikka ja patchit pysyvät samoina; vain luku muunnetaan.",
                "只改變參數面板裡速度的顯示單位，不影響車輛數值、物理或修補程式。切換後輸入框的數字會換算，實際車速不變。");
            Add("ttTuningSpeedValue",
                "最高速度，单位跟随设置里的选择（km/h 或 mph）。数值越大车越快；切换单位只换算显示，不改动车辆实际参数。",
                "Maximum speed, in the unit chosen in settings (km/h or mph). Higher means faster; switching units only converts the display, never the stored value.",
                "Velocidad máxima en la unidad elegida en ajustes (km/h o mph). Más alto = más rápido; cambiar la unidad solo convierte la pantalla.",
                "Vitesse maximale dans l'unité choisie dans les réglages (km/h ou mph). Plus élevé = plus rapide ; changer l'unité ne convertit que l'affichage.",
                "Höchstgeschwindigkeit in der eingestellten Einheit (km/h oder mph). Höher = schneller; Einheitswechsel ändert nur die Anzeige.",
                "Максимальная скорость в выбранных единицах (км/ч или миль/ч). Больше = быстрее; смена единиц меняет только отображение.",
                "最高速度。単位は設定で選択したもの（km/h または mph）。大きいほど速い。単位切替は表示のみで車両値は変わりません。",
                "Suurin nopeus valitussa yksikössä (km/h tai mph). Suurempi = nopeampi; yksikön vaihto muuttaa vain näyttöä.",
                "最高速度，單位跟隨設定裡的選擇（km/h 或 mph）。數值越大車越快；切換單位只換算顯示，不改動車輛實際參數。");
            Add("ttLang",
                "选择模组界面语言。选择\"跟随游戏语言\"将自动匹配游戏当前语言设置。",
                "Choose the mod interface language. \"Follow game language\" auto-matches the game's current setting.",
                "Elige el idioma. \"Seguir el juego\" lo ajusta automáticamente.",
                "Choisissez la langue. \"Suivre le jeu\" s'ajuste automatiquement.",
                "Wähle die Sprache. \"Spielsprache folgen\" passt automatisch an.",
                "Выберите язык. \"По языку игры\" — автоматически.",
                "言語を選択。\"ゲームの言語に従う\"で自動適合。",
                "Valitse kieli. \"Seuraa pelin kieltä\" valitsee automaattisesti.",
                "選擇模組介面語言。選擇「跟隨遊戲語言」將自動符合遊戲目前的語言設定。");

            Add("clTitle",
                "Realistic Vehicle Motion 已更新", "Realistic Vehicle Motion Updated",
                "Realistic Vehicle Motion actualizado", "Realistic Vehicle Motion mis à jour", "Realistic Vehicle Motion aktualisiert",
                "Realistic Vehicle Motion обновлён", "Realistic Vehicle Motion 更新済み", "Realistic Vehicle Motion päivitetty",
                "Realistic Vehicle Motion 已更新");
            Add("ok", "确定", "OK",
                "Aceptar", "OK", "OK",
                "Понятно", "了解", "Selvä", "確定");

            Add("clBody",
                // zh
                "Realistic Vehicle Motion 真实车辆运动 v1.2.0：\n" +
                "\n" +
                "【全新功能】\n" +
                "· 实时统计面板（按 F6 打开）：分「运行概览 / 路径平滑 / 车头转向 / 变道礼让 / 紧急制动 / 司机反应」六区显示模组实时数据；每项都有悬停说明，只在面板打开时统计，关闭后不占性能。\n" +
                "· 性能预设：设置里新增「低（性能优先）/ 中（推荐）/ 高（完整效果）/ 自定义」下拉。低档只开平滑变道、其余全部关闭；中档全部开启、所有值取推荐；高档全部开启、可调项全部拉满，应急限速不变。手动改任一开关会自动切到「自定义」。\n" +
                "· 一键导出诊断包到桌面：把已开启的日志和车辆参数打包成一个小文件夹，方便反馈问题。导出前先确认，文件夹名跟随界面语言，导出过程不卡界面。\n" +
                "\n" +
                "【体验优化】\n" +
                "· 车辆参数说明更清楚：灰色不可调的参数会写明原因，飞机、船只、列车显示对应术语而不是汽车的叫法。\n" +
                "· 日志自动维护：改用固定槽位循环写入，只保留最近 1-2 天的小文件，每个文件都有大小上限，长期游玩也不会越积越多。\n" +
                "· 变道更平顺：直行路段（含低速缓行）也会平滑变换车道，接近路口与弯道时仍保持原版转向，避免切弯。\n" +
                "\n" +
                "【细节打磨】\n" +
                "· 参数提示：悬停说明只在鼠标停在输入框上时显示，不再干扰其他操作。\n" +
                "· 兼容性：更新后自动保留你原有的全部设置，并兼容旧版配置文件名。\n" +
                "\n" +
                "修复了若干已知问题。感谢各位的支持与反馈！",
                // en
                "Realistic Vehicle Motion v1.2.0:\n" +
                "\n" +
                "New features\n" +
                "· Live statistics panel (press F6): real-time mod data in six sections - Overview, Path smoothing, Vehicle heading, Lane-change yielding, Emergency braking and Driver reaction. Every item has a hover hint, and counting only happens while the panel is open, so it costs nothing when closed.\n" +
                "· Performance presets: a new Low (performance first) / Medium (recommended) / High (full effects) / Custom dropdown in settings. Low = smooth lane changes only, all else off; Medium = everything on at recommended values; High = everything on with all settings maxed, emergency speed cap unchanged. Editing any single switch switches to Custom.\n" +
                "· Export diagnostics to Desktop: packs your enabled logs and vehicle settings into one small folder to make bug reports easier. It asks for confirmation first, the folder name follows your interface language, and exporting runs in the background without freezing the game.\n" +
                "\n" +
                "Improvements\n" +
                "· Clearer parameter hints: greyed-out, non-adjustable parameters now say why, and aircraft, ships and trains show matching terms instead of car wording.\n" +
                "· Automatic log upkeep: logs now use fixed rotating slots, keeping only the last 1-2 days of small files with a size cap per file, so long play sessions never pile up.\n" +
                "· Smoother lane changes: cars merge gently on straight roads even at low crawling speed, while junctions and corners keep the original steering to avoid cutting corners.\n" +
                "\n" +
                "Polish\n" +
                "· Parameter hints: tooltips now appear only when the cursor rests on the input box, so they no longer get in the way.\n" +
                "· Compatibility: all your existing settings are kept after updating, and the old config filename is still recognised.\n" +
                "\n" +
                "Corrected a number of known issues. Thanks for your support and feedback!",
                // es
                "Realistic Vehicle Motion v1.2.0:\n" +
                "\n" +
                "Nuevas funciones\n" +
                "· Panel de estadísticas en vivo (pulsa F6): datos del mod en tiempo real en seis secciones - Resumen, Suavizado de ruta, Orientación del vehículo, Cesión en cambio de carril, Frenado de emergencia y Reacción del conductor. Cada elemento tiene una pista al pasar el cursor, y solo se cuenta mientras el panel está abierto, así que no consume nada cuando está cerrado.\n" +
                "· Preajustes de rendimiento: nuevo desplegable Bajo (prioridad de rendimiento) / Medio (recomendado) / Alto (efectos completos) / Personalizado en ajustes. Bajo = solo cambios de carril suaves, todo lo demás apagado; Medio = todo activado con valores recomendados; Alto = todo activado con todos los ajustes al máximo, límite de emergencia sin cambios. Al cambiar cualquier opción se pasa a Personalizado.\n" +
                "· Exportar diagnósticos al escritorio: agrupa los registros activos y los ajustes del vehículo en una carpeta pequeña para facilitar los informes. Pide confirmación antes, el nombre de la carpeta sigue el idioma de la interfaz y la exportación se hace en segundo plano sin bloquear el juego.\n" +
                "\n" +
                "Mejorado\n" +
                "· Sugerencias más claras: los parámetros atenuados y no ajustables indican ahora por qué, y aviones, barcos y trenes muestran términos acordes en lugar de los del coche.\n" +
                "· Mantenimiento automático de registros: ahora usan ranuras fijas rotativas, conservan solo los archivos pequeños de los últimos 1-2 días y tienen un límite de tamaño por archivo, así que no se acumulan en partidas largas.\n" +
                "· Cambios de carril más suaves: los vehículos se incorporan con suavidad incluso a baja velocidad en tramos rectos; las intersecciones y curvas mantienen la dirección original para evitar cortar el giro.\n" +
                "\n" +
                "Detalles\n" +
                "· Pistas de parámetros: las sugerencias aparecen solo al dejar el cursor sobre el cuadro de entrada, para no estorbar.\n" +
                "· Compatibilidad: se conservan todos tus ajustes al actualizar y se sigue reconociendo el nombre anterior del archivo de configuración.\n" +
                "\n" +
                "Se corrigieron varios problemas conocidos. ¡Gracias por tu apoyo y tus comentarios!",
                // fr
                "Realistic Vehicle Motion v1.2.0 :\n" +
                "\n" +
                "Nouveautés\n" +
                "· Panneau de statistiques en direct (appuyez sur F6) : données du mod en temps réel en six sections - Aperçu, Lissage de trajectoire, Orientation du véhicule, Cession lors de changement de voie, Freinage d'urgence et Réaction du conducteur. Chaque élément dispose d'une infobulle, et le comptage ne se fait que lorsque le panneau est ouvert : aucun coût sinon.\n" +
                "· Préréglages de performance : nouveau menu Faible (performance prioritaire) / Moyen (recommandé) / Élevé (effets complets) / Personnalisé dans les réglages. Faible = uniquement les changements de voie doux, le reste désactivé ; Moyen = tout activé avec les valeurs recommandées ; Élevé = tout activé avec tous les réglages au maximum, limite d'urgence inchangée. Modifier un seul interrupteur passe en Personnalisé.\n" +
                "· Exporter les diagnostics sur le Bureau : regroupe les journaux actifs et les réglages des véhicules dans un petit dossier, pour faciliter les rapports. Une confirmation est demandée avant l'export, le nom du dossier suit la langue de l'interface et l'export se fait en arrière-plan sans figer le jeu.\n" +
                "\n" +
                "Amélioré\n" +
                "· Infobulles plus claires : les paramètres grisés et non réglables indiquent désormais pourquoi, et avions, navires et trains affichent des termes adaptés au lieu de ceux de la voiture.\n" +
                "· Entretien automatique des journaux : ils utilisent maintenant des emplacements fixes en rotation, ne conservent que les petits fichiers des 1-2 derniers jours et ont une taille maximale par fichier : plus d'accumulation lors des longues sessions.\n" +
                "· Changements de voie plus doux : les véhicules se fusionnent en douceur même à basse vitesse sur les tronçons droits ; intersections et virages gardent la direction d'origine pour éviter de couper le virage.\n" +
                "\n" +
                "Finition\n" +
                "· Infobulles de paramètres : elles n'apparaissent que lorsque le curseur repose sur le champ de saisie, pour ne plus gêner.\n" +
                "· Compatibilité : tous vos réglages sont conservés après la mise à jour et l'ancien nom du fichier de configuration reste reconnu.\n" +
                "\n" +
                "Plusieurs problèmes connus ont été corrigés. Merci de votre soutien et de vos retours !",
                // de
                "Realistic Vehicle Motion v1.2.0:\n" +
                "\n" +
                "Neue Funktionen\n" +
                "· Live-Statistikfenster (F6 drücken): Echtzeit-Mod-Daten in sechs Bereichen - Überblick, Pfadglättung, Fahrzeugausrichtung, Spurwechsel-Rücksicht, Notbremsung und Fahrerreaktion. Jeder Eintrag hat einen Hinweis beim Überfahren, und es wird nur gezählt, solange das Fenster offen ist - geschlossen kostet es nichts.\n" +
                "· Leistungsprofile: neues Dropdown Niedrig (Leistung zuerst) / Mittel (empfohlen) / Hoch (volle Effekte) / Benutzerdefiniert in den Einstellungen. Niedrig = nur sanfte Spurwechsel, sonst alles aus; Mittel = alles an mit empfohlenen Werten; Hoch = alles an mit allen Einstellungen auf Maximum, Notfall-Limit unverändert. Eine manuelle Änderung wechselt zu Benutzerdefiniert.\n" +
                "· Diagnose auf den Desktop exportieren: packt aktivierte Protokolle und Fahrzeugeinstellungen in einen kleinen Ordner, damit Fehlerberichte leichter gehen. Es wird vorher nach Bestätigung gefragt, der Ordnername folgt deiner Sprache und der Export läuft im Hintergrund ohne das Spiel zu blockieren.\n" +
                "\n" +
                "Verbessert\n" +
                "· Klarere Hinweise: ausgegraute, nicht verstellbare Parameter sagen jetzt, warum, und Flugzeuge, Schiffe und Züge zeigen passende Begriffe statt der Begriffe für Autos.\n" +
                "· Automatische Protokollpflege: Protokolle nutzen jetzt feste rotierende Plätze, behalten nur kleine Dateien der letzten 1-2 Tage und haben ein Größenlimit pro Datei - bei langen Sitzungen stapelt sich nichts mehr.\n" +
                "· Sanftere Spurwechsel: Fahrzeuge weicheln auch bei niedriger Geschwindigkeit auf geraden Abschnitten sanft; Kreuzungen und Kurven behalten das Originalverhalten, um Kurven nicht zu schneiden.\n" +
                "\n" +
                "Feinschliff\n" +
                "· Parameterhinweise: erscheinen jetzt nur, wenn der Cursor auf dem Eingabefeld liegt, und stören nicht mehr.\n" +
                "· Kompatibilität: alle bestehenden Einstellungen bleiben nach dem Update erhalten und der alte Name der Konfigurationsdatei wird weiterhin erkannt.\n" +
                "\n" +
                "Mehrere bekannte Probleme wurden korrigiert. Vielen Dank für Ihre Unterstützung und Ihr Feedback!",
                // ru
                "Realistic Vehicle Motion v1.2.0:\n" +
                "\n" +
                "Новые функции\n" +
                "· Панель живой статистики (нажмите F6): данные мода в реальном времени в шести разделах - Обзор, Сглаживание пути, Направление автомобиля, Уступка при смене полосы, Экстренное торможение и Реакция водителя. У каждого пункта есть подсказка, а подсчёт идёт только при открытой панели, поэтому в закрытом виде она ничего не стоит.\n" +
                "· Профили производительности: новый выпадающий список Низкий (приоритет скорости) / Средний (рекомендуется) / Высокий (полные эффекты) / Пользовательский в настройках. Низкий = только плавная смена полосы, остальное выключено; Средний = всё включено с рекомендуемыми значениями; Высокий = всё включено, все настройки на максимум, ограничение скорости скорой без изменений. Изменение любого переключателя переводит режим в Пользовательский.\n" +
                "· Экспорт диагностики на рабочий стол: упаковывает включённые журналы и настройки транспорта в небольшую папку, чтобы о проблемах было проще сообщить. Перед экспортом запрашивается подтверждение, имя папки следует за языком интерфейса, а экспорт идёт в фоне без зависания игры.\n" +
                "\n" +
                "Улучшено\n" +
                "· Более понятные подсказки: серые, ненастраиваемые параметры теперь объясняют, почему не действуют, а самолёты, корабли и поезда показывают подходящие термины вместо автомобильных.\n" +
                "· Автоматическое обслуживание журналов: теперь используется фиксированная ротация слотов, хранятся только небольшие файлы за последние 1-2 дня и есть предел размера каждого файла - при долгой игре ничего не накапливается.\n" +
                "· Более плавная смена полосы: транспорт плавно перестраивается даже на низкой скорости на прямых; перекрёстки и повороты сохраняют оригинальное поведение, чтобы не срезать поворот.\n" +
                "\n" +
                "Доработки\n" +
                "· Подсказки параметров: теперь появляются только при наведении курсора на поле ввода и больше не мешают.\n" +
                "· Совместимость: после обновления сохраняются все ваши настройки, а старое имя файла конфигурации по-прежнему распознаётся.\n" +
                "\n" +
                "Устранён ряд известных проблем. Спасибо за поддержку и отзывы!",
                // ja
                "Realistic Vehicle Motion v1.2.0:\n" +
                "\n" +
                "新機能\n" +
                "· リアルタイム統計パネル（F6 キー）：「概要 / パス平滑化 / 車両の向き / 車線変更の譲り合い / 緊急ブレーキ / ドライバー反応」の6項目で mod のデータをリアルタイム表示。各項目にホバーヒント付きで、パネルを開いている時だけ集計するため、閉じていれば負荷はかかりません。\n" +
                "· パフォーマンス設定：設定に「低（性能優先）/ 中（推奨）/ 高（完全な効果）/ カスタム」のドロップダウンを追加。低=滑らかな車線変更のみ、他はオフ。中=すべてオン、推奨値。高=すべてオン、調整可能な項目を最大に（緊急車の速度制限は変更せず）。いずれかの項目を手動で変更すると自動的に「カスタム」へ切り替わります。\n" +
                "· 診断をデスクトップへ書き出し：有効なログと車両設定を小さなフォルダーにまとめ、不具合報告を簡単にします。書き出し前に確認し、フォルダー名は表示言語に従い、書き出しはゲームを止めずにバックグラウンドで行われます。\n" +
                "\n" +
                "改善\n" +
                "· パラメーターのヒントを分かりやすく：灰色で調整不可の項目にはその理由を表示し、飛行機・船・列車には車用ではない適切な用語を表示します。\n" +
                "· ログの自動維持：固定スロットのローテーション方式に変更し、直近1〜2日の小さなファイルだけを保持、ファイルごとにサイズ上限も設定。長時間プレイでも溜まりません。\n" +
                "· より滑らかな車線変更：低速時も直線では滑らかに車線変更します。交差点やカーブでは従来の動作を維持し、カーブを切るのを防ぎます。\n" +
                "\n" +
                "微調整\n" +
                "· パラメーターヒント：カーソルを入力欄に置いた時だけ表示され、他の操作の邪魔をしません。\n" +
                "· 互換性：更新後も既存の設定はすべて保持され、旧い設定ファイル名も引き続き認識されます。\n" +
                "\n" +
                "既知の問題をいくつか修正しました。ご支援とご意見ありがとうございます！",
                // fi
                "Realistic Vehicle Motion v1.2.0:\n" +
                "\n" +
                "Uudet ominaisuudet\n" +
                "· Reaaliaikainen tilastopaneeli (paina F6): modin tiedot reaaliajassa kuudessa osiossa - Yleiskatsaus, Reitin pehmennys, Ajoneuvon suunta, Kaistanvaihdon väistäminen, Hätäjarrutus ja Kuljettajan reaktio. Jokaisessa kohdassa on vihje, ja laskenta tapahtuu vain paneelin ollessa auki, joten suljettuna se ei kuluta mitään.\n" +
                "· Suorituskykyasetukset: asetuksiin lisätty pudotusvalikko Matala (suorituskyky ensin) / Keski (suositus) / Korkea (kaikki tehosteet) / Mukautettu. Matala = vain pehmeät kaistanvaihdot, muu pois päältä; Keski = kaikki päällä suositusarvoilla; Korkea = kaikki päällä ja kaikki säädöt maksimissa (hätäajoneuvojen nopeusrajoitus ennallaan). Yksittäisen asetuksen muokkaus vaihtaa tilaan Mukautettu.\n" +
                "· Vie diagnoosit työpöydälle: kokoaa käytössä olevat lokit ja ajoneuvoasetukset pieneen kansioon, mikä helpottaa virheraporttien tekemistä. Ennen vientiä pyydetään vahvistus, kansion nimi noudattaa käyttöliittymän kieltä ja vienti tapahtuu taustalla jumiutumatta.\n" +
                "\n" +
                "Parannettu\n" +
                "· Selkeämmät vihjeet: harmaat, säädettömät parametrit kertovat nyt miksi ne eivät vaikuta, ja lentokoneet, laivat ja junat näyttävät sopivat termit auton termien sijaan.\n" +
                "· Lokien automaattinen huolto: lokit käyttävät nyt kiinteitä kiertäviä paikkoja, säilyttävät vain viimeisen 1-2 päivän pienet tiedostot ja tiedostokohtainen kokorajoitus on voimassa, joten pitkissä pelisessioissa ei kerry mitään.\n" +
                "· Pehmeämmät kaistanvaihdot: ajoneuvot vaihtavat kaistaa pehmeästi myös alhaisella nopeudella suorilla osuuksilla; risteykset ja kaarteet säilyttävät alkuperäisen toiminnan kaarteen leikkaamisen estämiseksi.\n" +
                "\n" +
                "Hienosäätö\n" +
                "· Parametrivihjeet: näkyvät nyt vain kun kursori on syöttökentällä, eivätkä enää häiritse muita toimia.\n" +
                "· Yhteensopivuus: kaikki nykyiset asetukset säilyvät päivityksen jälkeen ja vanha asetustiedostonimi tunnistetaan edelleen.\n" +
                "\n" +
                "Useita tunnettuja ongelmia korjattu. Kiitos tuestasi ja palautteestasi!",
                // zht
                "Realistic Vehicle Motion 真實車輛運動 v1.2.0：\n" +
                "\n" +
                "【全新功能】\n" +
                "· 即時統計面板（按 F6 開啟）：分「執行概覽 / 路徑平滑 / 車頭轉向 / 變道禮讓 / 緊急制動 / 司機反應」六區顯示模組即時數據；每項都有懸停說明，僅在面板開啟時統計，關閉後不佔效能。\n" +
                "· 效能預設：設定中新增「低（效能優先）/ 中（推薦）/ 高（完整效果）/ 自訂」下拉。低檔只開平滑變道、其餘全部關閉；中檔全部開啟、所有值為推薦；高檔全部開啟、可調項全部拉滿，應急限速不變。手動改任一開關會自動切到「自訂」。\n" +
                "· 一鍵匯出診斷包到桌面：把已開啟的日誌和車輛參數打包成一個小資料夾，方便回饋問題。匯出前先確認，資料夾名跟隨介面語言，匯出過程不卡介面。\n" +
                "\n" +
                "【體驗優化】\n" +
                "· 車輛參數說明更清楚：灰色不可調的參數會寫明原因，飛機、船隻、列車顯示對應術語而不是汽車的說法。\n" +
                "· 日誌自動維護：改用固定槽位循環寫入，只保留最近 1-2 天的小檔案，每個檔案都有大小上限，長時間遊玩也不會越積越多。\n" +
                "· 變道更平順：直行路段（含低速緩行）也會平滑變換車道，接近路口與彎道時仍保持原版轉向，避免切彎。\n" +
                "\n" +
                "【細節打磨】\n" +
                "· 參數提示：懸停說明只在滑鼠停在輸入框上時顯示，不再干擾其他操作。\n" +
                "· 相容性：更新後自動保留你原有的全部設定，並相容舊版設定檔名。\n" +
                "\n" +
                "修復了若干已知問題。感謝各位的支持與回饋！");

            // --- Live statistics panel (F6) ---
            Add("statsBtn",
                "打开实时统计", "Open live statistics", "Abrir estadísticas en vivo",
                "Ouvrir les statistiques en direct", "Live-Statistik öffnen",
                "Открыть живую статистику", "リアルタイム統計を開く",
                "Avaa live-tilastot", "開啟即時統計");
            Add("ttStats",
                "打开可视化统计窗口：分区域显示车辆运动各模块的实时数据。仅在窗口打开时统计，关闭后不产生性能开销。",
                "Opens a visual statistics window with live per-module vehicle data. Counting only happens while the window is open - no performance cost when closed.",
                "Abre una ventana de estadísticas visuales con datos en vivo. Solo cuenta mientras está abierta; sin coste cuando está cerrada.",
                "Ouvre une fenêtre de statistiques visuelles avec des données en direct. Ne compte que pendant l'ouverture - aucun coût sinon.",
                "Öffnet ein Fenster mit Live-Statistiken pro Modul. Zählt nur, solange das Fenster offen ist - sonst kein Aufwand.",
                "Открывает окно живой статистики по модулям. Подсчёт идёт только при открытом окне - без затрат при закрытом.",
                "車両運動の各モジュールのリアルタイム統計を表示します。ウィンドウ表示中のみ集計し、閉じている時は負荷がありません。",
                "Avaa visuaalisen tilaston ikkunan ajoneuvon moduulien live-tiedoilla. Laskenta tapahtuu vain ikkunan ollessa auki - ei kuormaa suljettuna.",
                "開啟可視化統計視窗，分區顯示車輛運動各模組的即時數據。僅在視窗開啟時統計，關閉後不產生效能開銷。");
            Add("statsTitle",
                "实时统计", "Live statistics", "Estadísticas en vivo",
                "Statistiques en direct", "Live-Statistik",
                "Живая статистика", "リアルタイム統計",
                "Live-tilastot", "即時統計");
            Add("statsHint",
                "数据从打开窗口时开始累计，关闭即停止。小字为项目，大字为数值。",
                "Data accumulates from the moment you open the window and stops when you close it. Small text = metric, large text = value.",
                "Los datos se acumulan desde que abres la ventana y se detienen al cerrarla. Texto pequeño = métrica, grande = valor.",
                "Les données s'accumulent depuis l'ouverture et s'arrêtent à la fermeture. Petit texte = métrique, grand texte = valeur.",
                "Die Daten werden ab dem Öffnen gesammelt und beim Schließen gestoppt. Kleiner Text = Wertbezeichnung, große Zahl = Wert.",
                "Данные копятся с момента открытия и останавливаются при закрытии. Мелкий текст = показатель, крупный = значение.",
                "ウィンドウを開いた時から集計を開始し、閉じると停止します。小さい文字が項目、大きい文字が数値です。",
                "Tiedot kertyvät ikkunan avaamisesta ja pysähtyvät suljettaessa. Pieni teksti = mittari, suuri teksti = arvo.",
                "數據從開啟視窗時開始累計，關閉即停止。小字為項目，大字為數值。");
            Add("stSecOverview",
                "运行概览", "Overview", "Resumen",
                "Aperçu", "Überblick",
                "Обзор", "概要",
                "Yleiskatsaus", "執行概覽");
            Add("stSecPath",
                "路径平滑", "Path smoothing", "Suavizado de ruta",
                "Lissage de trajectoire", "Pfadglättung",
                "Сглаживание пути", "パス平滑化",
                "Reitin pehmennys", "路徑平滑");
            Add("stSecHeading",
                "车头转向", "Vehicle heading", "Orientación del vehículo",
                "Orientation du véhicule", "Fahrzeugausrichtung",
                "Направление автомобиля", "車両の向き",
                "Ajoneuvon suunta", "車頭轉向");
            Add("stSecYield",
                "变道礼让", "Lane-change yielding", "Cesión en cambio de carril",
                "Cession lors de changement de voie", "Spurwechsel-Rücksicht",
                "Уступка при смене полосы", "車線変更の譲り合い",
                "Kaistanvaihdon väistäminen", "變道禮讓");
            Add("stSecEmergency",
                "应急车辆", "Emergency vehicles", "Vehículos de emergencia",
                "Véhicules d'urgence", "Notfallfahrzeuge",
                "Аварийные машины", "緊急車両",
                "Hätäajoneuvot", "應急車輛");
            Add("stSecReaction",
                "司机反应", "Driver reaction", "Reacción del conductor",
                "Réaction du conducteur", "Reaktion des Fahrers",
                "Реакция водителя", "運転者の反応",
                "Kuljettajan reaktio", "司機反應");
            Add("stElapsed",
                "统计时长", "Elapsed", "Transcurrido",
                "Écoulé", "Laufzeit",
                "Прошло", "経過時間",
                "Kulunut", "統計時長");
            Add("stFrames",
                "渲染回调", "Render calls", "Llamadas de renderizado",
                "Appels de rendu", "Render-Aufrufe",
                "Вызовы рендера", "レンダー呼び出し",
                "Render-kutsut", "渲染回調");
            Add("stPathMods",
                "平滑生效", "Smoothing applied", "Suavizado aplicado",
                "Lissage appliqué", "Glättung angewendet",
                "Сглаживание применено", "平滑適用回数",
                "Pehmennystä tehty", "平滑生效");
            Add("stErrors",
                "异常次数", "Errors", "Errores",
                "Erreurs", "Fehler",
                "Ошибки", "エラー回数",
                "Virheet", "異常次數");
            Add("stLookahead",
                "前瞻距离", "Lookahead", "Distancia de anticipación",
                "Distance d'anticipation", "Vorausschau",
                "Опережение", "先読み距離",
                "Ennakointi", "前瞻距離");
            Add("stTurnGuard",
                "路口回退", "Junction fallback", "Fallback en cruce",
                "Repli aux carrefours", "Kreuzungs-Fallback",
                "Возврат на перекрёстке", "交差点フォールバック",
                "Risteyksen varatila", "路口回退");
            Add("stLowMerge",
                "低速并入", "Low-speed merges", "Incorporaciones a baja velocidad",
                "Fusions à basse vitesse", "Langsame Zusammenschlüsse",
                "Медленные перестроения", "低速合流",
                "Hitaat yhdistymiset", "低速並入");
            Add("stPathEntries",
                "路径处理", "Path entries", "Entradas de ruta",
                "Entrées de trajectoire", "Pfad-Einträge",
                "Обработка пути", "パス処理",
                "Reittimerkinnät", "路徑處理");
            Add("stSmall",
                "平滑帧数", "Smoothed frames", "Fotogramas suavizados",
                "Images lissées", "Geglättete Frames",
                "Сглаженные кадры", "平滑フレーム",
                "Pehmennetyt ruudut", "平滑幀數");
            Add("stTurnPass",
                "原生转弯", "Vanilla turns", "Giros originales",
                "Virages d'origine", "Original-Kurven",
                "Повороты (оригинал)", "標準の曲がり角",
                "Alkuperäiset käännökset", "原生轉彎");
            Add("stCatchUp",
                "追赶次数", "Catch-ups", "Recuperaciones",
                "Rattrapages", "Aufholvorgänge",
                "Догон", "追いつき回数",
                "Kiinniotot", "追趕次數");
            Add("stMaxDelta",
                "最大转角", "Max turn", "Giro máximo",
                "Virage max.", "Max. Lenkwinkel",
                "Макс. поворот", "最大旋回角",
                "Suurin käännös", "最大轉角");
            Add("stYields",
                "礼让次数", "Yields", "Cesiones",
                "Cessions", "Rücksichten",
                "Уступки", "譲り合い回数",
                "Väistämiset", "禮讓次數");
            Add("stYieldAngle",
                "礼让角度", "Yield angle", "Ángulo de cesión",
                "Angle de cession", "Rücksichtswinkel",
                "Угол уступки", "譲り合い角度",
                "Väistyskulma", "禮讓角度");
            Add("stYieldSlow",
                "平均减速", "Avg slowdown", "Ralentimiento medio",
                "Ralentissement moyen", "Ø Verlangsamung",
                "Ср. замедление", "平均減速",
                "Keskim. hidastus", "平均減速");
            Add("stEmergCaps",
                "限速次数", "Speed caps", "Límites de velocidad",
                "Limites de vitesse", "Geschwindigkeitsbegrenzungen",
                "Ограничения скорости", "速度制限回数",
                "Nopeusrajoitukset", "限速次數");
            Add("stEmergCapAvg",
                "平均削减", "Avg reduction", "Reducción media",
                "Réduction moyenne", "Ø Reduktion",
                "Ср. снижение", "平均削減",
                "Keskim. vähennys", "平均削減");
            Add("stEmergYields",
                "让道次数", "Pull-overs", "Apartados",
                "Déplacements sur bas-côté", "Ausweichvorgänge",
                "Объезды", "道を譲る回数",
                "Väistöön siirtymät", "讓道次數");
            Add("stEmergSlows",
                "减速次数", "Slowdowns", "Ralentimientos",
                "Ralentissements", "Verlangsamungen",
                "Замедления", "減速回数",
                "Hidastukset", "減速次數");
            Add("stReactStarts",
                "起步次数", "Starts", "Arranques",
                "Démarrages", "Starts",
                "Трогания", "発進回数",
                "Lähtökerrat", "起步次數");
            Add("stReactDelay",
                "平均延迟", "Avg delay", "Retraso medio",
                "Retard moyen", "Ø Verzögerung",
                "Ср. задержка", "平均遅延",
                "Keskim. viive", "平均延遲");
            Add("stReactHolds",
                "保持次数", "Holds", "Retenciones",
                "Maintiens", "Haltevorgänge",
                "Удержания", "保持回数",
                "Pito", "保持次數");

            // --- v1.2.0: hover hints for each live-stat card (keys tt*).
            // L.TrimTip strips full stops from tt* values in all languages.
            Add("ttElapsed",
                "窗口打开后累计的时间", "Time accumulated since the window opened",
                "Tiempo acumulado desde que se abrió la ventana",
                "Temps écoulé depuis l'ouverture de la fenêtre",
                "Seit Öffnen des Fensters verstrichene Zeit",
                "Время с момента открытия окна",
                "ウィンドウを開いてからの経過時間",
                "Aika ikkunan avaamisesta lähtien",
                "視窗開啟後累計的時間");
            Add("ttFrames",
                "车辆渲染调用次数，确认补丁在运行", "Vehicle render callbacks, confirms the patch is running",
                "Llamadas de renderizado de vehículos, confirma que el parche funciona",
                "Appels de rendu des véhicules, confirme que le patch fonctionne",
                "Fahrzeug-Render-Aufrufe, bestätigt den laufenden Patch",
                "Вызовы рендера транспорта, патч активен",
                "車両のレンダー呼び出し、パッチ稼働を確認",
                "Ajoneuvojen render-kutsut, vahvistaa patchin toimivan",
                "車輛渲染回呼次數，確認修補程式在運行");
            Add("ttPathMods",
                "车头前瞻距离被拉长的次数", "Times the vehicle lookahead was stretched",
                "Veces que se amplió la anticipación del vehículo",
                "Nombre de fois où l'anticipation du véhicule a été allongée",
                "Wie oft die Vorausschau des Fahrzeugs verlängert wurde",
                "Сколько раз увеличивалось опережение транспорта",
                "車両の先読み距離が延長された回数",
                "Kertoja, jolloin ajoneuvon ennakointia pidennettiin",
                "車頭前瞻距離被拉長的次數");
            Add("ttErrors",
                "被捕获的异常次数，正常应为0", "Swallowed exceptions, should stay at 0",
                "Excepciones capturadas, debería ser 0",
                "Exceptions interceptées, devrait rester à 0",
                "Abgefangene Ausnahmen, sollte 0 bleiben",
                "Перехваченные ошибки, должно быть 0",
                "捕捉された例外、通常は0",
                "Siepityt poikkeukset, pitäisi olla 0",
                "被捕獲的異常次數，正常應為0");
            Add("ttLookahead",
                "平均原始前瞻与平滑后前瞻，单位米", "Average original vs smoothed lookahead, in metres",
                "Anticipación original y suavizada media, en metros",
                "Anticipation originale et lissée moyenne, en mètres",
                "Mittlere originale und geglättete Vorausschau, in Metern",
                "Среднее исходное и сглаженное опережение, в метрах",
                "元の先読みと平滑後の平均、メートル",
                "Keskimääräinen alkuperäinen ja pehmennetty ennakointi, metreissä",
                "平均原始前瞻與平滑後前瞻，單位公尺");
            Add("ttTurnGuard",
                "转弯时保持原版前瞻的次数", "Times turns kept the vanilla lookahead",
                "Veces que los giros mantuvieron la anticipación original",
                "Fois où les virages ont gardé l'anticipation d'origine",
                "Wie oft Kurven die Original-Vorausschau behielten",
                "Сколько раз повороты сохраняли исходное опережение",
                "曲がる際に標準の先読みを保持した回数",
                "Kertoja, jolloin käännökset säilyttivät alkuperäisen ennakoinnin",
                "轉彎時保持原版前瞻的次數");
            Add("ttLowMerge",
                "低速车辆并入车流的次数", "Times slow vehicles merged into traffic",
                "Veces que vehículos lentos se incorporaron al tráfico",
                "Fois où des véhicules lents se sont insérés dans le trafic",
                "Wie oft langsame Fahrzeuge in den Verkehr einfuhren",
                "Сколько раз медленные машины вливались в поток",
                "低速車両が車線に合流した回数",
                "Kertoja, jolloin hitaat ajoneuvot yhdistyivät liikenteeseen",
                "低速車輛併入車流的次數");
            Add("ttPathEntries",
                "车辆路径更新被调用的次数", "Times the vehicle path update ran",
                "Veces que se ejecutó la actualización de ruta",
                "Fois où la mise à jour de trajectoire a eu lieu",
                "Wie oft die Pfadaktualisierung lief",
                "Сколько раз запускалось обновление пути",
                "車両パス更新が呼ばれた回数",
                "Kertoja, jolloin reittipäivitys suoritettiin",
                "車輛路徑更新被呼叫的次數");
            Add("ttSmall",
                "小幅车头朝向被平滑的帧数", "Frames where small heading changes were smoothed",
                "Fotogramas con pequeños cambios de rumbo suavizados",
                "Images où de petits changements de cap furent lissés",
                "Frames, in denen kleine Richtungsänderungen geglättet wurden",
                "Кадры сглаживания небольших изменений направления",
                "小さな向きの変化を平滑化したフレーム数",
                "Ruutuja, joissa pieniä suuntamuutoksia pehmennettiin",
                "小幅車頭朝向被平滑的幀數");
            Add("ttMaxDelta",
                "本窗口内单帧最大转角", "Largest single-frame turn since opening",
                "Mayor giro en un solo fotograma desde la apertura",
                "Plus grand virage en une image depuis l'ouverture",
                "Größte Einzelframe-Drehung seit dem Öffnen",
                "Максимальный поворот за кадр с момента открытия",
                "ウィンドウ開始以降の1フレーム最大回転角",
                "Suurin yhden ruudun käännös avaamisesta lähtien",
                "本視窗內單幀最大轉角");
            Add("ttYields",
                "为前车减速让行的次数", "Times a follower slowed to yield",
                "Veces que un vehículo redujo velocidad para ceder",
                "Fois où un véhicule ralentit pour céder",
                "Wie oft ein Fahrzeug zum Ausweichen abbremste",
                "Сколько раз машина замедлялась, чтобы уступить",
                "前車に譲るため減速した回数",
                "Kertoja, jolloin ajoneuvo hidasti väistääkseen",
                "為前車減速讓行的次數");
            Add("ttYieldAngle",
                "让行时的平均夹角", "Average angle when yielding",
                "Ángulo medio al ceder",
                "Angle moyen lors de la cession",
                "Durchschnittswinkel beim Ausweichen",
                "Средний угол при уступке",
                "譲り合い時の平均角度",
                "Keskimääräinen kulma väistettäessä",
                "讓行時的平均夾角");
            Add("ttYieldSlow",
                "让行时的平均减速量，米每秒", "Average slowdown while yielding, metres per second",
                "Ralentimiento medio al ceder, metros por segundo",
                "Ralentissement moyen lors de la cession, mètres par seconde",
                "Mittlere Verlangsamung beim Ausweichen, Meter pro Sekunde",
                "Среднее замедление при уступке, метров в секунду",
                "譲り合い時の平均減速、メートル毎秒",
                "Keskimääräinen hidastus väistettäessä, metriä sekunnissa",
                "讓行時的平均減速量，公尺每秒");
            Add("ttEmergCaps",
                "应急车超速被限制的次数", "Times a responder's excessive speed was capped",
                "Veces que se limitó la velocidad excesiva de un vehículo de emergencia",
                "Fois où la vitesse excessive d'un véhicule d'urgence fut limitée",
                "Wie oft überhöhte Geschwindigkeit eines Einsatzfahrzeugs begrenzt wurde",
                "Сколько раз ограничивалась скорость аварийной машины",
                "緊急車両の過剰速度が制限された回数",
                "Kertoja, jolloin hätäajoneuvon ylinopeus rajoitettiin",
                "應急車超速被限制的次數");
            Add("ttEmergCapAvg",
                "平均削减的目标速度，米每秒", "Average target speed removed, metres per second",
                "Reducción media de velocidad objetivo, metros por segundo",
                "Réduction moyenne de vitesse cible, mètres par seconde",
                "Mittlere Reduktion der Zielgeschwindigkeit, Meter pro Sekunde",
                "Среднее снижение целевой скорости, метров в секунду",
                "削減された目標速度の平均、メートル毎秒",
                "Keskimääräinen tavoitenopeuden vähennys, metriä sekunnissa",
                "平均削減的目標速度，公尺每秒");
            Add("ttReactStarts",
                "停车后产生起步延迟的次数", "Times a stopped vehicle got a start delay",
                "Veces que un vehículo detenido tuvo un retraso de arranque",
                "Fois où un véhicule arrêté eut un délai de démarrage",
                "Wie oft ein stehendes Fahrzeug eine Startverzögerung erhielt",
                "Сколько раз остановленная машина получила задержку старта",
                "停止車両に発進遅延が発生した回数",
                "Kertoja, jolloin pysähtynyt ajoneuvo sai käynnistysviiveen",
                "停車後產生起步延遲的次數");
            Add("ttReactDelay",
                "平均起步反应延迟，秒", "Average start-reaction delay, seconds",
                "Retraso medio de reacción al arrancar, segundos",
                "Délai moyen de réaction au démarrage, secondes",
                "Mittlere Startreaktions-Verzögerung, Sekunden",
                "Средняя задержка реакции на старт, секунды",
                "平均発進反応遅延、秒",
                "Keskimääräinen käynnistysreaktion viive, sekuntia",
                "平均起步反應延遲，秒");
            Add("ttReactHolds",
                "起步反应期间保持低速的次数", "Times target speed was held low while reacting",
                "Veces que la velocidad objetivo se mantuvo baja al reaccionar",
                "Fois où la vitesse cible resta basse pendant la réaction",
                "Wie oft die Zielgeschwindigkeit während der Reaktion niedrig gehalten wurde",
                "Сколько раз целевая скорость держалась низкой во время реакции",
                "発進反応中に目標速度を低く保った回数",
                "Kertoja, jolloin tavoitenopeus pidettiin alhaisena reaktion aikana",
                "起步反應期間保持低速的次數");

            // --- Vehicle tuning + road rumble (added with AVO replacement) ---
            AddShort("bumpLabel",
                "路况颠簸", "Road rumble", "路況顛簸");
            AddShort("bumpOff",
                "关闭", "Off", "關閉");
            AddShort("bumpWeak",
                "弱（推荐）", "Weak (recommended)", "弱（建議）");
            AddShort("bumpMedium",
                "中", "Medium", "中");
            AddShort("bumpStrong",
                "强", "Strong", "強");
            AddShort("ttBump",
                "路面越差颠簸越明显；前轮先过坑、后轮随后。好路不颠，最坏路也只是偶尔轻颠。仅作用于道路车辆。",
                "Worse roads rumble more; front wheels hit a bump before the rear. Good roads stay smooth, the worst roads only rumble occasionally. Road vehicles only.",
                "路面越差顛簸越明顯；前輪先過坑、後輪隨後。好路不顛，最壞路也只是偶爾輕顛。僅作用於道路車輛。");
            AddShort("tuningBtn",
                "车辆参数设置", "Vehicle parameters", "車輛參數設定");
            AddShort("ttTuning",
                "逐车调整速度/加速/刹车/转向/悬挂/侧倾，或按类别一键套用预设。自动读取你原来的 AVO 配置。",
                "Tune speed/accel/braking/turning/suspension/lean per vehicle, or apply presets by category. Your existing AVO config is imported automatically.",
                "逐車調整速度/加速/煞車/轉向/懸吊/側傾，或按類別一鍵套用預設。自動讀取你原本的 AVO 設定。");
            AddShort("tuningTitle",
                "车辆参数", "Vehicle Parameters", "車輛參數");
            AddShort("tuningCategory",
                "车辆类别", "Vehicle category", "車輛類別");
            AddShort("tuningVehicle",
                "车辆", "Vehicle", "車輛");
            AddShort("tuningApplyCat",
                "套用本类预设", "Apply category preset", "套用本類預設");
            AddShort("tuningApplyAll",
                "套用全部预设", "Apply all presets", "套用全部預設");
            AddShort("tuningSave",
                "保存", "Save", "儲存");
            AddShort("tuningBack",
                "返回", "Back", "返回");
            AddShort("tuningHint",
                "选择类别后可一键套用该类预设，或选中具体车辆逐项微调。参数对所有同类车辆生效。",
                "Pick a category to apply its preset, or select one vehicle to fine-tune. Values apply to all vehicles of that type.",
                "選擇類別後可一鍵套用該類預設，或選取特定車輛逐項微調。參數對所有同類車輛生效。");
            AddShort("transparencyCheck",
                "面板半透明", "Semi-transparent panels",
                "面板半透明");
            AddShort("ttTransparency",
                "勾选：面板半透明，可以看到后面的游戏画面；取消：面板完全不透明。",
                "Checked: panels are semi-transparent. Unchecked: panels are fully opaque.",
                "勾選：面板半透明，可以看到後面的遊戲畫面；取消：面板完全不透明。");
            AddShort("toolbarCheck",
                "在游戏主工具栏显示按钮", "Show button on the main toolbar",
                "在遊戲主工具欄顯示按鈕");
            AddShort("ttToolbar",
                "勾选后在游戏底部主工具栏末尾加入车辆参数按钮，点击只打开车辆参数面板；模组设置请按 F6 或在选项里打开。取消则移除该按钮。",
                "Adds a vehicle-parameters button at the end of the in-game main toolbar. It opens only the vehicle window; mod settings are on F6 / Options. Uncheck to remove the button.",
                "勾選後在遊戲底部主工具欄末尾加入車輛參數按鈕，點擊只開啟車輛參數面板；模組設定請按 F6 或在選項裡開啟。取消則移除該按鈕。");
            AddShort("tuningAll",
                "全部车辆", "All vehicles", "全部車輛");
            AddShort("tuningPreview",
                "车辆预览（拖动旋转 · 滚轮缩放）", "Vehicle preview (drag to rotate · wheel to zoom)",
                "車輛預覽（拖曳旋轉 · 滾輪縮放）");
            AddShort("tuningRangeError",
                "超出范围值", "Value out of range", "超出範圍值");
            AddShort("tuningInputHint",
                "可直接输入数值，超出范围会提示且不会应用。",
                "Type a value directly; out-of-range values are rejected with a red hint.",
                "可直接輸入數值，超出範圍會提示且不會套用。");
            AddShort("tuningSearch",
                "搜索", "Search", "搜尋");
            AddShort("tuningNoVehicles",
                "尚未加载任何车辆。\n\n主菜单/开始界面不会载入车辆资产。请先进入一张游戏地图（新游戏或载入存档），再从内容管理器或主工具栏打开本面板，即可看到并编辑全部车辆。",
                "No vehicles are loaded.\n\nThe main menu does not load any vehicle assets. Please enter a city first (new game or load a save), then open this panel from the content manager or main toolbar to see and edit all vehicles.",
                "尚未載入任何車輛。\n\n主選單/開始介面不會載入車輛資產。請先進入一張遊戲地圖（新遊戲或載入存檔），再從內容管理器或主工具列開啟本面板，即可看到並編輯全部車輛。");
            AddShort("tuningNoMatch",
                "没有符合当前类别或搜索词的车辆。",
                "No vehicle matches the current category or search term.",
                "沒有符合目前類別或搜尋詞的車輛。");
            AddShort("tuningEnabled",
                "允许生成此车辆", "Vehicle enabled", "允許生成此車輛");
            AddShort("tuningSyncConsist",
                "同步到整列车", "Apply to whole consist", "同步到整列車");
            AddShort("ttTuningSyncConsist",
                "勾选后，修改车头/机车参数会同步到该列车的所有车厢；仅对带车厢的列车有效。",
                "When checked, editing the engine also updates every carriage in the same train. Only shown for vehicles with coupled cars.",
                "勾選後，修改車頭/機車參數會同步到該列車的所有車廂；僅對附掛車廂的車輛有效。");
            AddShort("tuningUseColor",
                "使用车辆颜色变化", "Use colour variations", "使用車輛顏色變化");
            AddShort("tuningImport",
                "导入", "Import", "匯入");
            AddShort("ttTuningImport",
                "从游戏用户目录读取配置文件并立即应用：优先读 RVM_VehicleTuning.xml，没有则读 AVO 的 AdvancedVehicleOptions_VehicleData.xml。文件放在与存档相同的目录（Cities_Skylines），也可放在游戏用户数据目录；没有文件时保持现状",
                "Reads a config file from the game user folder and applies it at once: RVM_VehicleTuning.xml first, otherwise AVO's AdvancedVehicleOptions_VehicleData.xml. Put the file in the Cities_Skylines folder next to your saves, or in the game's user data folder; nothing changes if no file is found",
                "從遊戲使用者目錄讀取設定檔並立即套用：優先讀 RVM_VehicleTuning.xml，沒有則讀 AVO 的 AdvancedVehicleOptions_VehicleData.xml。檔案放在與存檔相同的目錄（Cities_Skylines），也可放在遊戲使用者資料目錄；沒有檔案時保持現狀");
            AddShort("tuningExport",
                "导出", "Export", "匯出");
            AddShort("ttTuningExport",
                "把所有车辆当前参数写入游戏用户目录下的 RVM_VehicleTuning.xml，导出后会打开文件夹并选中该文件。Cities_Skylines 文件夹与存档同目录；游戏用户数据目录为 %LOCALAPPDATA%\\Colossal Order\\Cities_Skylines",
                "Writes all current vehicle settings to RVM_VehicleTuning.xml in the game user folder, then opens that folder with the file selected. The Cities_Skylines folder is next to your saves and also at %LOCALAPPDATA%\\Colossal Order\\Cities_Skylines",
                "把所有車輛目前參數寫入遊戲使用者目錄下的 RVM_VehicleTuning.xml，匯出後會開啟資料夾並選取該檔案。Cities_Skylines 資料夾與存檔同目錄；遊戲使用者資料目錄為 %LOCALAPPDATA%\\Colossal Order\\Cities_Skylines");
            AddShort("tuningResetAll",
                "全部恢复", "Reset all", "全部還原");
            AddShort("ttTuningResetAll",
                "把所有车辆恢复成默认参数",
                "Restore every vehicle to its default values",
                "把所有車輛還原成預設參數");
            AddShort("tuningResetConfirm",
                "确定要把所有车辆恢复成默认参数吗？此操作会覆盖你保存的全部逐车设置",
                "Restore every vehicle to its default values? This overwrites all of your saved per-vehicle settings",
                "確定要把所有車輛還原成預設參數嗎？此操作會覆蓋你儲存的全部逐車設定");
            AddShort("tuningAutosave",
                "改动自动保存", "Changes save automatically", "改動自動儲存");
            AddShort("tuningUnsaved",
                "未保存", "Unsaved", "未儲存");
            AddShort("tuningSaved",
                "已保存", "Saved", "已儲存");
            AddShort("ttTuningFollow",
                "点击随机定位并跟随城市中一辆该类型的车辆，按住 Shift 可保持当前缩放；左侧红色按钮可取消跟随",
                "Click to randomly locate and follow a vehicle of this type in the city; hold Shift to keep the current zoom; the red button on the left stops following",
                "點擊隨機定位並跟隨城市中一輛該類型的車輛，按住 Shift 可保持目前縮放；左側紅色按鈕可取消跟隨");
            AddShort("ttTuningStopFollow",
                "点击取消跟随，恢复自由视角（不会删除车辆）",
                "Click to stop following and return to free camera (the vehicle is not removed)",
                "點擊取消跟隨並返回自由視角（不會刪除車輛）");
            AddShort("tuningFollowBtn",
                "跟随此车", "Follow this vehicle", "跟隨此車");
            AddShort("ttTuningFollowBtn",
                "点击随机跟随一辆该类型的车辆，视角会自动跟过去；再点一次换一辆。移动视角即可取消跟随。",
                "Click to randomly follow a vehicle of this type; the camera moves to it. Click again for another one. Moving the camera clears the follow.",
                "點擊隨機跟隨一輛該類型的車輛，視角會自動跟過去；再點一次換一輛。移動視角即可取消跟隨。");
            AddShort("tuningRestore",
                "恢复此车", "Restore this vehicle", "還原此車");
            AddShort("ttTuningRestore",
                "把这辆车恢复成默认参数",
                "Restore this vehicle to its default values",
                "將這輛車還原成預設參數");
            AddShort("tuningMaxSpeed",
                "最高速度", "Max speed", "最高速度");
            AddShort("ttTuningMaxSpeed",
                "单位 km/h，数值越大车越快。",
                "In km/h. Higher means faster.",
                "單位 km/h，數值越大車越快。");
            AddShort("tuningAccel",
                "加速", "Accel", "加速");
            AddShort("ttTuningAccel",
                "起步与提速的快慢，数值越大越猛。",
                "How quickly the vehicle picks up speed.",
                "起步與提速的快慢，數值越大越猛。");
            AddShort("tuningBraking",
                "刹车", "Braking", "煞車");
            AddShort("ttTuningBraking",
                "刹车的强度，数值越大停得越快。",
                "Braking strength. Higher stops sooner.",
                "煞車的強度，數值越大停得越快。");
            AddShort("tuningTurning",
                "转向", "Turning", "轉向");
            AddShort("ttTuningTurning",
                "转弯半径相关，数值越大转向越灵活。",
                "Cornering ability. Higher turns tighter.",
                "轉彎半徑相關，數值越大轉向越靈活。");
            AddShort("tuningSprings",
                "悬挂", "Springs", "懸吊");
            AddShort("ttTuningSprings",
                "弹簧强度，影响车身高度与回弹。",
                "Spring strength; affects ride height and bounce.",
                "彈簧強度，影響車身高度與回彈。");
            AddShort("tuningDampers",
                "减震", "Dampers", "減震");
            AddShort("ttTuningDampers",
                "阻尼强度，越大越不容易晃动。",
                "Damping strength; higher means less sway.",
                "阻尼強度，越大越不容易晃動。");
            AddShort("tuningLean",
                "侧倾", "Lean", "側傾");
            AddShort("ttTuningLean",
                "过弯时车身侧倾系数。",
                "Body lean multiplier when cornering.",
                "過彎時車身側傾係數。");
            AddShort("tuningNod",
                "俯仰", "Nod", "俯仰");
            AddShort("ttTuningNod",
                "加减速时车头俯仰系数。",
                "Body pitch multiplier when accelerating or braking.",
                "加減速時車頭俯仰係數。");
            // Type-specific parameter wording (AVO-style): aircraft use flight
            // terms, ships use sailing terms, rail uses traction terms.
            AddShort("tuneCruiseSpeed", "巡航速度", "Cruise speed", "巡航速度");
            AddShort("tuneSailSpeed", "航行速度", "Sail speed", "航行速度");
            AddShort("tuneClimbAccel", "爬升加速", "Climb accel", "爬升加速");
            AddShort("tuneTractionAccel", "牵引加速", "Traction accel", "牽引加速");
            AddShort("tuneApproachBrake", "进近减速", "Approach brake", "進近減速");
            AddShort("tuneTurnResponse", "转向响应", "Turn response", "轉向響應");
            AddShort("tuneRoll", "横滚幅度", "Roll", "橫滾幅度");
            AddShort("tunePitch", "俯仰幅度", "Pitch", "俯仰幅度");
            AddShort("ttTuningUseColor",
                "允许这辆车使用随机颜色变化。",
                "Let this vehicle use random colour variations.",
                "允許這輛車使用隨機顏色變化。");
            AddShort("ttTuningEnabled",
                "取消勾选后游戏不再自动生成这种车辆",
                "Uncheck to stop the game spawning this vehicle",
                "取消勾選後遊戲不再自動生成這種車輛");
            AddShort("ttToolbarTuning",
                "打开车辆参数面板（设置面板请按 F6 或进入选项）。",
                "Open the vehicle parameters window (press F6 or use Options for the settings window).",
                "開啟車輛參數面板（設定面板請按 F6 或進入選項）。");

            // --- French / Japanese for the tuning panel (AddShort keys) ---
            AddFrJa("bumpLabel", "Secousses de la route", "道路の揺れ");
            AddFrJa("bumpOff", "Désactivé", "オフ");
            AddFrJa("bumpWeak", "Faible (recommandé)", "弱（推奨）");
            AddFrJa("bumpMedium", "Moyen", "中");
            AddFrJa("bumpStrong", "Fort", "強");
            AddFrJa("ttBump",
                "Plus la route est mauvaise, plus les secousses sont fortes ; les roues avant passent sur le nid-de-poule avant les arrière. Une bonne route reste lisse, la pire secoue seulement à l'occasion. Véhicules routiers uniquement.",
                "路面が悪いほど揺れが強くなり、前輪が先に凹凸を通過し後輪が続きます。良い道路は揺れず、最悪の道路も時々軽く揺れる程度です。道路車両のみに適用されます。");
            AddFrJa("tuningBtn", "Paramètres des véhicules", "車両パラメータ");
            AddFrJa("ttTuning",
                "Réglez vitesse/accélération/freinage/direction/suspension/inclinaison par véhicule, ou appliquez des préréglages par catégorie. Votre configuration AVO existante est importée automatiquement.",
                "車両ごとに速度/加速/制動/操舵/サスペンション/傾きを調整、またはカテゴリ別のプリセットを適用。既存のAVO設定は自動的に読み込まれます。");
            AddFrJa("tuningTitle", "Paramètres des véhicules", "車両パラメータ");
            AddFrJa("tuningCategory", "Catégorie de véhicule", "車両カテゴリ");
            AddFrJa("tuningVehicle", "Véhicule", "車両");
            AddFrJa("tuningApplyCat", "Appliquer le préréglage de catégorie", "カテゴリのプリセットを適用");
            AddFrJa("tuningApplyAll", "Appliquer tous les préréglages", "すべてのプリセットを適用");
            AddFrJa("tuningSave", "Enregistrer", "保存");
            AddFrJa("tuningBack", "Retour", "戻る");
            AddFrJa("tuningHint",
                "Choisissez une catégorie pour appliquer son préréglage, ou sélectionnez un véhicule pour un réglage fin. Les valeurs s'appliquent à tous les véhicules de ce type.",
                "カテゴリを選んでプリセットを適用するか、車両を選んで詳細調整できます。値は同種のすべての車両に適用されます。");
            AddFrJa("transparencyCheck", "Panneaux semi-transparents", "パネルを半透明にする");
            AddFrJa("ttTransparency",
                "Coché : panneaux semi-transparents. Décoché : panneaux entièrement opaques.",
                "オン：パネルが半透明になります。オフ：パネルは完全に不透明になります。");
            AddFrJa("toolbarCheck", "Afficher le bouton dans la barre principale", "メインツールバーにボタンを表示");
            AddFrJa("ttToolbar",
                "Ajoute un bouton de paramètres des véhicules à la fin de la barre principale. Il n'ouvre que la fenêtre des véhicules ; les réglages du mod sont sur F6 / Options. Décocher pour retirer le bouton.",
                "メインツールバーの末尾に車両パラメータボタンを追加します。このボタンは車両ウィンドウのみを開きます。Mod設定はF6/オプションから開きます。オフにするとボタンを削除します。");
            AddFrJa("tuningAll", "Tous les véhicules", "すべての車両");
            AddFrJa("tuningPreview", "Aperçu du véhicule (glisser pour tourner · molette pour zoomer)", "車両プレビュー（ドラッグで回転 · ホイールで拡大縮小）");
            AddFrJa("tuningRangeError", "Valeur hors limites", "範囲外の値");
            AddFrJa("tuningInputHint",
                "Saisissez une valeur directement ; les valeurs hors limites sont refusées avec un avertissement rouge.",
                "数値を直接入力できます。範囲外の値は赤い警告で拒否されます。");
            AddFrJa("tuningSearch", "Rechercher", "検索");
            AddFrJa("tuningNoVehicles",
                "Aucun véhicule chargé.\n\nLe menu principal ne charge aucun véhicule. Entrez d'abord dans une ville (nouvelle partie ou chargement), puis ouvrez ce panneau depuis le gestionnaire de contenu ou la barre principale.",
                "車両が読み込まれていません。\n\nメインメニューでは車両アセットが読み込まれません。まず都市に入り（新規またはセーブ読み込み）、コンテンツマネージャーやメインツールバーからこのパネルを開いてください。");
            AddFrJa("tuningNoMatch", "Aucun véhicule ne correspond à la catégorie ou à la recherche.", "現在のカテゴリまたは検索語に一致する車両がありません。");
            AddFrJa("tuningEnabled", "Véhicule activé", "車両を有効にする");
            AddFrJa("tuningSyncConsist", "Appliquer à tout le train", "編成全体に適用");
            AddFrJa("ttTuningSyncConsist",
                "Si cette option est activée, modifier la locomotive met aussi à jour toutes les voitures du même train. Elle n'apparaît que pour les véhicules avec des wagons attelés.",
                "オンにすると、機関車の設定を変更した際に同じ列車のすべての車両にも適用されます。車両を連結している列車にのみ表示されます。");
            AddFrJa("tuningUseColor", "Utiliser les variations de couleur", "色のバリエーションを使用");
            AddFrJa("tuningImport", "Importer", "読み込み");
            AddFrJa("ttTuningImport", "Lit un fichier de configuration du dossier utilisateur du jeu et l'applique aussitôt : RVM_VehicleTuning.xml en priorité, sinon AdvancedVehicleOptions_VehicleData.xml d'AVO. Placez le fichier dans le dossier Cities_Skylines à côté des sauvegardes, ou dans le dossier de données utilisateur du jeu ; rien ne change si aucun fichier n'est trouvé.", "ゲームのユーザーフォルダから設定ファイルを読み込み即座に適用します。RVM_VehicleTuning.xml を優先し、なければ AVO の AdvancedVehicleOptions_VehicleData.xml を読みます。ファイルはセーブと同じ Cities_Skylines フォルダ、またはゲームのユーザーデータフォルダに置いてください。ファイルが無い場合は何も変わりません。");
            AddFrJa("tuningExport", "Exporter", "書き出し");
            AddFrJa("ttTuningExport", "Écrit tous les réglages de véhicules dans RVM_VehicleTuning.xml du dossier utilisateur du jeu, puis ouvre le dossier avec le fichier sélectionné. Le dossier Cities_Skylines se trouve à côté des sauvegardes et aussi dans %LOCALAPPDATA%\\Colossal Order\\Cities_Skylines.", "すべての車両設定をゲームのユーザーフォルダの RVM_VehicleTuning.xml に書き出し、ファイルを選択した状態でフォルダを開きます。Cities_Skylines フォルダはセーブと同じ場所、および %LOCALAPPDATA%\\Colossal Order\\Cities_Skylines にあります。");
            AddFrJa("tuningResetAll", "Tout réinitialiser", "すべてリセット");
            AddFrJa("ttTuningResetAll", "Restaure tous les véhicules à leurs valeurs par défaut.", "すべての車両を初期値に戻します。");
            AddFrJa("tuningResetConfirm", "Restaurer tous les véhicules à leurs valeurs par défaut ? Cela écrase tous vos réglages enregistrés.", "すべての車両を初期値に戻しますか？保存した個別設定はすべて上書きされます。");
            AddFrJa("tuningAutosave", "Modifications enregistrées automatiquement", "変更は自動保存されます");
            AddFrJa("tuningUnsaved", "Non enregistré", "未保存");
            AddFrJa("tuningSaved", "Enregistré", "保存済み");
            AddFrJa("ttTuningFollow", "Cliquez pour localiser et suivre au hasard un véhicule de ce type en ville ; maintenez Maj pour conserver le zoom ; le bouton rouge à gauche arrête le suivi.", "クリックすると都市内のこの種類の車両をランダムに特定して追跡します。Shift を押しながらで現在のズームを維持、左の赤いボタンで追跡を停止します。");
            AddFrJa("ttTuningStopFollow", "Cliquez pour arrêter le suivi et revenir à la caméra libre (le véhicule n'est pas supprimé).", "クリックすると追跡を停止して自由カメラに戻ります（車両は削除されません）。");
            AddFrJa("tuningFollowBtn", "Suivre ce véhicule", "この車両を追跡");
            AddFrJa("ttTuningFollowBtn", "Cliquez pour suivre au hasard un véhicule de ce type ; la caméra s'y déplace. Cliquez à nouveau pour en changer. Déplacer la caméra annule le suivi.", "クリックするとこの種類の車両をランダムに追跡し、カメラが移動します。もう一度クリックすると別の車両へ。カメラを動かすと追跡が解除されます。");
            AddFrJa("tuningRestore", "Restaurer ce véhicule", "この車両をリセット");
            AddFrJa("ttTuningRestore", "Restaure ce véhicule à ses valeurs par défaut.", "この車両を初期値に戻します。");
            AddFrJa("tuningMaxSpeed", "Vitesse max", "最高速度");
            AddFrJa("ttTuningMaxSpeed", "En km/h. Plus la valeur est élevée, plus le véhicule est rapide.", "km/h単位。値が大きいほど車が速くなります。");
            AddFrJa("tuningAccel", "Accélération", "加速");
            AddFrJa("ttTuningAccel", "Vitesse à laquelle le véhicule accélère.", "車両が加速する速さです。");
            AddFrJa("tuningBraking", "Freinage", "制動");
            AddFrJa("ttTuningBraking", "Puissance de freinage. Plus élevé = arrêt plus rapide.", "制動の強さ。大きいほど早く停止します。");
            AddFrJa("tuningTurning", "Direction", "操舵");
            AddFrJa("ttTuningTurning", "Aptitude en virage. Plus élevé = virage plus serré.", "旋回性能。大きいほど小回りが利きます。");
            AddFrJa("tuningSprings", "Suspension", "サスペンション");
            AddFrJa("ttTuningSprings", "Raideur des ressorts ; influe sur la hauteur et le rebond.", "バネの強さ。車高と反発に影響します。");
            AddFrJa("tuningDampers", "Amortisseurs", "ダンパー");
            AddFrJa("ttTuningDampers", "Force d'amortissement ; plus élevé = moins de balancement.", "減衰力。大きいほど揺れにくくなります。");
            AddFrJa("tuningLean", "Inclinaison", "傾き");
            AddFrJa("ttTuningLean", "Facteur d'inclinaison de la carrosserie en virage.", "旋回時の車体の傾き係数です。");
            AddFrJa("tuningNod", "Tangage", "ピッチ");
            AddFrJa("ttTuningNod", "Facteur de tangage de la carrosserie à l'accélération/freinage.", "加速・制動時の車体のピッチ係数です。");
            AddFrJa("tuneCruiseSpeed", "Vitesse de croisière", "巡航速度");
            AddFrJa("tuneSailSpeed", "Vitesse de navigation", "航行速度");
            AddFrJa("tuneClimbAccel", "Accélération en montée", "上昇加速");
            AddFrJa("tuneTractionAccel", "Accélération de traction", "牽引加速");
            AddFrJa("tuneApproachBrake", "Frein d'approche", "進入減速");
            AddFrJa("tuneTurnResponse", "Réponse en virage", "転向応答");
            AddFrJa("tuneRoll", "Amplitude de roulis", "ロール振幅");
            AddFrJa("tunePitch", "Amplitude de tangage", "ピッチ振幅");
            AddFrJa("ttTuningUseColor", "Autorise ce véhicule à utiliser des variations de couleur aléatoires.", "この車両がランダムな色のバリエーションを使用できるようにします。");
            AddFrJa("ttTuningEnabled", "Décochez pour empêcher le jeu de générer ce véhicule", "オフにするとゲームがこの車両を生成しなくなります");
            AddFrJa("ttToolbarTuning", "Ouvre la fenêtre des paramètres des véhicules (F6 ou Options pour les réglages).", "車両パラメータウィンドウを開きます（設定はF6またはオプションから）。");

            // --- Delete vehicles ---
            AddShort("tuningRemoveType",
                "删除此类所有车辆", "Delete all of this type", "刪除這類所有車輛");
            AddShort("tuningRemoveAll",
                "删除全部车辆", "Delete all vehicles", "刪除全部車輛");
            AddShort("ttTuningRemoveType",
                "删除地图上路面上和停放中的所有这种车辆。",
                "Remove every spawned and parked vehicle of this type on the map.",
                "刪除地圖上路面上與停放中的所有這種車輛。");
            AddShort("ttTuningRemoveAll",
                "删除地图上所有正在行驶和停放的车辆。",
                "Remove all spawned and parked vehicles on the map.",
                "刪除地圖上所有行駛中與停放的車輛。");
            AddFrJa("tuningRemoveType", "Supprimer tous les véhicules de ce type", "この種類の車両をすべて削除");
            AddFrJa("tuningRemoveAll", "Supprimer tous les véhicules", "すべての車両を削除");
            AddFrJa("ttTuningRemoveType", "Supprime tous les véhicules de ce type, en circulation ou garés.", "この種類の車両（走行中・停車中）をすべて削除します。");
            AddFrJa("ttTuningRemoveAll", "Supprime tous les véhicules en circulation ou garés sur la carte.", "マップ上のすべての車両（走行中・停車中）を削除します。");

            // --- Spanish / German / Russian / Finnish for every tuning key ---
            // (zh/en/zht come from AddShort, fr/ja from AddFrJa above.)
            AddRest("bumpLabel", "Baches de la carretera", "Straßenunebenheiten", "Неровности дороги", "Tien kuopat");
            AddRest("bumpOff", "Desactivado", "Aus", "Отключено", "Pois");
            AddRest("bumpWeak", "Débil (recomendado)", "Schwach (empfohlen)", "Слабо (рекомендуется)", "Heikko (suositus)");
            AddRest("bumpMedium", "Medio", "Mittel", "Средне", "Keski");
            AddRest("bumpStrong", "Fuerte", "Stark", "Сильно", "Voimakas");
            AddRest("ttBump",
                "Cuanto peor está la carretera, más fuertes son los baches: las ruedas delanteras pasan primero el bache y las traseras después. Una carretera buena no vibra y la peor solo vibra de vez en cuando. Solo afecta a vehículos de carretera.",
                "Je schlechter die Straße, desto stärker das Ruckeln: die Vorderräder überfahren die Unebenheit zuerst, die Hinterräder folgen. Gute Straßen bleiben ruhig, die schlechteste ruckelt nur gelegentlich. Nur für Straßenfahrzeuge.",
                "Чем хуже дорога, тем сильнее тряска: передние колёса наезжают на неровность первыми, задние следуют. Хорошая дорога не трясёт, худшая — лишь изредка. Только для наземного транспорта.",
                "Mitä huonompi tie, sitä voimakkaampi ravistelu: eturenkaat ylittävät kuopan ensin ja takarenkaat seuraavat. Hyvä tie pysyy sileänä, huonoin ravistelee vain silloin tällöin. Vain maantieajoneuvoille.");
            AddRest("tuningBtn", "Parámetros de vehículos", "Fahrzeugparameter", "Параметры транспорта", "Ajoneuvon asetukset");
            AddRest("ttTuning",
                "Ajusta velocidad/aceleración/frenado/dirección/suspensión/inclinación por vehículo, o aplica preset por categoría. Tu configuración AVO se importa automáticamente.",
                "Geschwindigkeit/Beschleunigung/Bremse/Lenkung/Federung/Neigung pro Fahrzeug einstellen oder Presets nach Kategorie anwenden. Deine AVO-Konfiguration wird automatisch übernommen.",
                "Настройте скорость/разгон/торможение/руль/подвеску/крен для каждого авто или примените пресеты по категориям. Ваш конфиг AVO импортируется автоматически.",
                "Säädä nopeutta/kiihtyvyyttä/jarrutusta/ohjausta/jousia/kallistusta ajoneuvokohtaisesti tai käytä luokkakohtaisia esiasetuksia. AVO-asetuksesi tuodaan automaattisesti.");
            AddRest("tuningTitle", "Parámetros de vehículos", "Fahrzeugparameter", "Параметры транспорта", "Ajoneuvon asetukset");
            AddRest("tuningCategory", "Categoría de vehículo", "Fahrzeugkategorie", "Категория транспорта", "Ajoneuvoluokka");
            AddRest("tuningVehicle", "Vehículo", "Fahrzeug", "Транспорт", "Ajoneuvo");
            AddRest("tuningApplyCat", "Aplicar preset de categoría", "Kategorie-Preset anwenden", "Применить пресет категории", "Käytä luokan esiasetusta");
            AddRest("tuningApplyAll", "Aplicar todos los presets", "Alle Presets anwenden", "Применить все пресеты", "Käytä kaikkia esiasetuksia");
            AddRest("tuningSave", "Guardar", "Speichern", "Сохранить", "Tallenna");
            AddRest("tuningBack", "Atrás", "Zurück", "Назад", "Takaisin");
            AddRest("tuningHint",
                "Elige una categoría para aplicar su preset, o selecciona un vehículo para ajustarlo. Los valores se aplican a todos los vehículos de ese tipo.",
                "Kategorie wählen und Preset anwenden oder ein Fahrzeug zum Feintunen auswählen. Werte gelten für alle Fahrzeuge dieses Typs.",
                "Выберите категорию для пресета или транспорт для точной настройки. Значения действуют на все авто этого типа.",
                "Valitse luokka esiasetuksen käyttöön tai ajoneuvo hienosäätöön. Arvot koskevat kaikkia saman tyypin ajoneuvoja.");
            AddRest("transparencyCheck", "Paneles semitransparentes", "Halbtransparente Fenster", "Полупрозрачные панели", "Puoliläpinäkyvät paneelit");
            AddRest("ttTransparency",
                "Marcado: paneles semitransparentes; puedes ver el juego detrás. Sin marcar: paneles totalmente opacos.",
                "Aktiviert: halbtransparente Fenster, das Spiel dahinter ist sichtbar. Deaktiviert: Fenster vollständig deckend.",
                "Включено: полупрозрачные панели, игровой мир виден позади. Выключено: панели полностью непрозрачны.",
                "Päällä: paneelit ovat puoliläpinäkyviä ja peli näkyy takana. Pois: paneelit ovat täysin läpinäkymättömiä.");
            AddRest("toolbarCheck", "Mostrar botón en la barra principal", "Schaltfläche in der Hauptleiste anzeigen", "Показать кнопку на главной панели", "Näytä painikkeen päätyökalupalkissa");
            AddRest("ttToolbar",
                "Añade un botón de parámetros al final de la barra principal; abre solo la ventana de vehículos. Los ajustes del mod están en F6 / Opciones. Desmarca para quitar el botón.",
                "Fügt am Ende der Hauptleiste eine Fahrzeugparameter-Schaltfläche hinzu; öffnet nur das Fahrzeugfenster. Mod-Einstellungen über F6 / Optionen. Deaktivieren entfernt die Schaltfläche.",
                "Добавляет кнопку параметров в конец главной панели; открывает только окно транспорта. Настройки мода — F6 / Параметры. Снимите галочку, чтобы убрать кнопку.",
                "Lisää ajoneuvoasetuspainikkeen päätyökalupalkin loppuun; avaa vain ajoneuvoikkunan. Modin asetukset F6 / Asetukset. Pois päältä poistaa painikkeen.");
            AddRest("tuningAll", "Todos los vehículos", "Alle Fahrzeuge", "Все транспортные средства", "Kaikki ajoneuvot");
            AddRest("tuningPreview", "Vista previa (arrastrar para girar · rueda para zoom)", "Vorschau (ziehen zum Drehen · Rad zum Zoomen)", "Предпросмотр (тяните для поворота · колесо для масштаба)", "Esikatselu (vedä kääntääksesi · rulla zoomaa)");
            AddRest("tuningRangeError", "Valor fuera de rango", "Wert außerhalb des Bereichs", "Значение вне диапазона", "Arvo alueen ulkopuolella");
            AddRest("tuningInputHint",
                "Puedes escribir el valor directamente; los valores fuera de rango se rechazan con un aviso rojo.",
                "Wert direkt eingeben; Werte außerhalb des Bereichs werden mit roter Warnung abgelehnt.",
                "Значение можно ввести напрямую; значения вне диапазона отклоняются с красным предупреждением.",
                "Voit kirjoittaa arvon suoraan; alueen ulkopuolella olevat arvot hylätään punaisella varoituksella.");
            AddRest("tuningSearch", "Buscar", "Suchen", "Поиск", "Hae");
            AddRest("tuningNoVehicles",
                "No hay vehículos cargados.\n\nEl menú principal no carga vehículos. Entra primero en una ciudad (partida nueva o carga) y abre este panel desde el gestor de contenido o la barra principal.",
                "Keine Fahrzeuge geladen.\n\nDas Hauptmenü lädt keine Fahrzeuge. Betrete zuerst eine Stadt (neues Spiel oder Laden) und öffne das Fenster über den Inhalts-Manager oder die Hauptleiste.",
                "Транспорт не загружен.\n\nГлавное меню не загружает транспорт. Сначала войдите в город (новая игра или загрузка), затем откройте панель через менеджер контента или главную панель.",
                "Ajoneuvoja ei ole ladattu.\n\nPäävalikko ei lataa ajoneuvoja. Siirry ensin kaupunkiin (uusi peli tai lataus) ja avaa paneeli sisältönhallinnasta tai päätyökalupalkista.");
            AddRest("tuningNoMatch", "Ningún vehículo coincide con la categoría o la búsqueda.", "Kein Fahrzeug passt zur Kategorie oder Suche.", "Нет транспорта, соответствующего категории или запросу.", "Yksikään ajoneuvo ei vastaa luokkaa tai hakua.");
            AddRest("tuningEnabled", "Permitir generar este vehículo", "Dieses Fahrzeug erzeugen", "Разрешить спавн этого транспорта", "Salli tämän ajoneuvon luonti");
            AddRest("tuningSyncConsist", "Aplicar a todo el tren", "Auf ganzen Zug anwenden", "Применить ко всему поезду", "Käytä koko junaan");
            AddRest("ttTuningSyncConsist",
                "Si está activado, al editar la locomotora también se actualizan todos los coches del mismo tren. Solo se muestra en vehículos con coches acoplados.",
                "Wenn aktiviert, werden Änderungen an der Lokomotive auf alle Wagen desselben Zuges übertragen. Nur bei Fahrzeugen mit angekoppelten Wagen sichtbar.",
                "Если включено, изменение локомотива также применяется ко всем вагонам того же поезда. Показывается только для транспорта с прицепными вагонами.",
                "Jos valinta on päällä, veturin muokkaus päivittää myös kaikki saman junan vaunut. Näkyy vain ajoneuvoille, joissa on kytkettyjä vaunuja.");
            AddRest("tuningUseColor", "Usar variaciones de color", "Farbvarianten verwenden", "Использовать варианты окраски", "Käytä värivariaatioita");
            AddRest("tuningImport", "Importar", "Importieren", "Импорт", "Tuo");
            AddRest("ttTuningImport", "Lee un archivo de configuración de la carpeta de usuario del juego y lo aplica: primero RVM_VehicleTuning.xml, si no, AdvancedVehicleOptions_VehicleData.xml de AVO. Pon el archivo en la carpeta Cities_Skylines junto a tus partidas, o en la carpeta de datos de usuario del juego; si no hay archivo no cambia nada.", "Liest eine Konfigurationsdatei aus dem Benutzerordner des Spiels und wendet sie sofort an: zuerst RVM_VehicleTuning.xml, sonst die AVO-Datei AdvancedVehicleOptions_VehicleData.xml. Die Datei gehört in den Ordner Cities_Skylines neben die Speicherstände oder in den Benutzerdatenordner des Spiels; ohne Datei ändert sich nichts.", "Читает файл настроек из папки пользователя игры и сразу применяет его: сначала RVM_VehicleTuning.xml, иначе AdvancedVehicleOptions_VehicleData.xml из AVO. Положите файл в папку Cities_Skylines рядом с сохранениями или в папку данных пользователя игры; без файла ничего не изменится.", "Lukee asetustiedoston pelin käyttäjäkansiosta ja ottaa sen heti käyttöön: ensin RVM_VehicleTuning.xml, muuten AVO:n AdvancedVehicleOptions_VehicleData.xml. Laita tiedosto Cities_Skylines-kansioon tallennusten viereen tai pelin käyttäjätietokansioon; ilman tiedostoa mikään ei muutu.");
            AddRest("tuningExport", "Exportar", "Exportieren", "Экспорт", "Vie");
            AddRest("ttTuningExport", "Escribe todos los ajustes de vehículos en RVM_VehicleTuning.xml en la carpeta de usuario del juego y abre la carpeta con el archivo seleccionado. Cities_Skylines está junto a tus partidas y también en %LOCALAPPDATA%\\Colossal Order\\Cities_Skylines.", "Schreibt alle Fahrzeugeinstellungen nach RVM_VehicleTuning.xml im Benutzerordner des Spiels und öffnet den Ordner mit markierter Datei. Cities_Skylines liegt neben den Speicherständen und unter %LOCALAPPDATA%\\Colossal Order\\Cities_Skylines.", "Записывает все настройки транспорта в RVM_VehicleTuning.xml в папке пользователя игры и открывает папку с выделенным файлом. Папка Cities_Skylines находится рядом с сохранениями и по адресу %LOCALAPPDATA%\\Colossal Order\\Cities_Skylines.", "Kirjoittaa kaikkien ajoneuvojen asetukset tiedostoon RVM_VehicleTuning.xml pelin käyttäjäkansiossa ja avaa kansion tiedosto valittuna. Cities_Skylines on tallennusten vieressä ja osoitteessa %LOCALAPPDATA%\\Colossal Order\\Cities_Skylines.");
            AddRest("tuningResetAll", "Restablecer todo", "Alle zurücksetzen", "Сбросить всё", "Palauta kaikki");
            AddRest("ttTuningResetAll", "Restaura todos los vehículos a sus valores predeterminados.", "Setzt alle Fahrzeuge auf ihre Standardwerte zurück.", "Возвращает весь транспорт к значениям по умолчанию.", "Palauttaa kaikki ajoneuvot oletusarvoihin.");
            AddRest("tuningResetConfirm", "¿Restaurar todos los vehículos a sus valores predeterminados? Esto sobrescribe todas tus configuraciones guardadas.", "Alle Fahrzeuge auf ihre Standardwerte zurücksetzen? Dies überschreibt alle gespeicherten Einstellungen.", "Вернуть весь транспорт к значениям по умолчанию? Это перезапишет все ваши сохранённые настройки.", "Palautetaanko kaikki ajoneuvot oletusarvoihin? Tämä ylikirjoittaa kaikki tallennetut asetukset.");
            AddRest("tuningAutosave", "Los cambios se guardan automáticamente", "Änderungen werden automatisch gespeichert", "Изменения сохраняются автоматически", "Muutokset tallentuvat automaattisesti");
            AddRest("tuningUnsaved", "Sin guardar", "Ungespeichert", "Не сохранено", "Ei tallennettu");
            AddRest("tuningSaved", "Guardado", "Gespeichert", "Сохранено", "Tallennettu");
            AddRest("ttTuningFollow", "Haz clic para localizar y seguir al azar un vehículo de este tipo en la ciudad; mantén Mayús para conservar el zoom; el botón rojo de la izquierda detiene el seguimiento.", "Klicken, um zufällig ein Fahrzeug dieses Typs in der Stadt zu finden und ihm zu folgen; Umschalt gedrückt halten, um den Zoom zu behalten; der rote Knopf links beendet die Verfolgung.", "Нажмите, чтобы случайно выбрать транспорт этого типа в городе и следовать за ним; удерживайте Shift, чтобы сохранить масштаб; красная кнопка слева прекращает слежение.", "Napsauta löytääksesi satunnaisesti tämän tyyppisen ajoneuvon kaupungista ja seurataksesi sitä; pidä Shiftiä painettuna zoomauksen säilyttämiseksi; vasen punainen painike lopettaa seuraamisen.");
            AddRest("ttTuningStopFollow", "Haz clic para dejar de seguir y volver a la cámara libre (el vehículo no se elimina).", "Klicken, um die Verfolgung zu beenden und zur freien Kamera zurückzukehren (das Fahrzeug wird nicht gelöscht).", "Нажмите, чтобы прекратить слежение и вернуться к свободной камере (транспорт не удаляется).", "Napsauta lopettaaksesi seuraamisen ja palataksesi vapaaseen kameraan (ajoneuvoa ei poisteta).");
            AddRest("tuningFollowBtn", "Seguir este vehículo", "Diesem Fahrzeug folgen", "Следовать за этим транспортом", "Seuraa tätä ajoneuvoa");
            AddRest("ttTuningFollowBtn", "Haz clic para seguir al azar un vehículo de este tipo; la cámara se moverá a él. Haz clic de nuevo para cambiar de vehículo. Mover la cámara cancela el seguimiento.", "Klicken, um zufällig ein Fahrzeug dieses Typs zu verfolgen; die Kamera bewegt sich dorthin. Erneut klicken für ein anderes Fahrzeug. Bewegen der Kamera beendet die Verfolgung.", "Нажмите, чтобы случайно выбрать транспорт этого типа и следовать за ним; камера переместится к нему. Нажмите снова, чтобы выбрать другой. Движение камеры прекращает слежение.", "Napsauta seurataksesi satunnaisesti tämän tyyppistä ajoneuvoa; kamera siirtyy sen luokse. Napsauta uudelleen vaihtaaksesi ajoneuvoa. Kameran siirtäminen lopettaa seuraamisen.");
            AddRest("tuningRestore", "Restaurar este vehículo", "Dieses Fahrzeug zurücksetzen", "Восстановить этот транспорт", "Palauta tämä ajoneuvo");
            AddRest("ttTuningRestore", "Restaura este vehículo a sus valores predeterminados.", "Setzt dieses Fahrzeug auf seine Standardwerte zurück.", "Возвращает этот транспорт к значениям по умолчанию.", "Palauttaa tämän ajoneuvon oletusarvoihin.");
            AddRest("tuningMaxSpeed", "Velocidad máx.", "Höchstgeschwindigkeit", "Макс. скорость", "Suurin nopeus");
            AddRest("ttTuningMaxSpeed", "En km/h. Cuanto mayor, más rápido.", "In km/h. Höher bedeutet schneller.", "В км/ч. Чем больше, тем быстрее.", "Km/h. Suurempi = nopeampi.");
            AddRest("tuningAccel", "Aceleración", "Beschleunigung", "Разгон", "Kiihtyvyys");
            AddRest("ttTuningAccel", "Qué tan rápido acelera; cuanto mayor, más potente.", "Wie schnell das Fahrzeug beschleunigt; höher = kräftiger.", "Как быстро набирает скорость; больше = резвее.", "Kuinka nopeasti ajoneuvo kiihtyy; suurempi = voimakkaampi.");
            AddRest("tuningBraking", "Frenado", "Bremsen", "Торможение", "Jarrutus");
            AddRest("ttTuningBraking", "Fuerza de frenado; cuanto mayor, para antes.", "Bremskraft; höher = früherer Stopp.", "Сила торможения; больше = быстрее останов.", "Jarrutusvoima; suurempi = nopeammin pysähtyy.");
            AddRest("tuningTurning", "Dirección", "Lenkung", "Управляемость", "Ohjaus");
            AddRest("ttTuningTurning", "Relacionado con el radio de giro; cuanto mayor, más ágil.", "Beeinflusst den Wendekreis; höher = wendiger.", "Связано с радиусом поворота; больше = маневреннее.", "Liittyy kääntösäteeseen; suurempi = ketterämpi.");
            AddRest("tuningSprings", "Suspensión", "Federung", "Подвеска", "Jousitus");
            AddRest("ttTuningSprings", "Rigidez de los muelles; afecta a la altura y al rebote.", "Federhärte; beeinflusst Höhe und Federn.", "Жёсткость пружин; влияет на высоту и отдачу.", "Jousien jäykkyys; vaikuttaa korkeuteen ja kimmoisuuteen.");
            AddRest("tuningDampers", "Amortiguación", "Dämpfer", "Амортизаторы", "Vaimentimet");
            AddRest("ttTuningDampers", "Fuerza de amortiguación; cuanto mayor, menos balanceo.", "Dämpferkraft; höher = weniger Wackeln.", "Сила амортизации; больше = меньше раскачивания.", "Vaimennusvoima; suurempi = vähemmän heiluntaa.");
            AddRest("tuningLean", "Inclinación", "Neigung", "Крен", "Kallistus");
            AddRest("ttTuningLean", "Factor de inclinación de la carrocería al girar.", "Neigungsfaktor der Karosserie in Kurven.", "Коэффициент крена кузова в поворотах.", "Korin kallistuskerroin kaarteissa.");
            AddRest("tuningNod", "Cabeceo", "Nicken", "Продольный крен", "Nyökytys");
            AddRest("ttTuningNod", "Factor de cabeceo al acelerar o frenar.", "Nickfaktor bei Beschleunigung/Bremsung.", "Коэффициент продольного крена при разгоне/торможении.", "Korin nyökytyskerroin kiihdytyksessä tai jarrutuksessa.");
            AddRest("tuneCruiseSpeed", "Velocidad de crucero", "Reisegeschwindigkeit", "Крейсерская скорость", "Risteilynopeus");
            AddRest("tuneSailSpeed", "Velocidad de navegación", "Fahrgeschwindigkeit", "Скорость плавания", "Purjehdusnopeus");
            AddRest("tuneClimbAccel", "Aceleración de ascenso", "Steigbeschleunigung", "Ускорение набора высоты", "Nousukiihdytys");
            AddRest("tuneTractionAccel", "Aceleración de tracción", "Zugkraftbeschleunigung", "Тяговое ускорение", "Vetokiihdytys");
            AddRest("tuneApproachBrake", "Freno de aproximación", "Anflugbremse", "Торможение при заходе", "Lähestymisjarru");
            AddRest("tuneTurnResponse", "Respuesta de giro", "Lenkreaktion", "Реакция на поворот", "Käännösvaste");
            AddRest("tuneRoll", "Amplitud de balanceo", "Rollamplitude", "Амплитуда крена", "Rälliampere");
            AddRest("tunePitch", "Amplitud de cabeceo", "Nickamplitude", "Амплитуда тангажа", "Nyökkäysampere");
            AddRest("ttTuningUseColor", "Permite que este vehículo use variaciones de color aleatorias.", "Erlaubt diesem Fahrzeug zufällige Farbvarianten.", "Разрешить этому транспорту случайные варианты окраски.", "Salli tämän ajoneuvon käyttää satunnaisia värivariaatioita.");
            AddRest("ttTuningEnabled", "Sin marcar, el juego deja de generar este vehículo", "Deaktiviert verhindert, dass das Spiel dieses Fahrzeug erzeugt", "Снимите галочку — игра перестанет спавнить этот транспорт", "Pois päältä peli ei enää luo tätä ajoneuvoa");
            AddRest("ttToolbarTuning", "Abre los parámetros de vehículos (F6 u Opciones para los ajustes).", "Öffnet die Fahrzeugparameter (F6 oder Optionen für Einstellungen).", "Открывает параметры транспорта (F6 / Параметры для настроек).", "Avaa ajoneuvoasetukset (asetukset F6 / Asetukset).");
            AddRest("tuningRemoveType", "Eliminar todos los vehículos de este tipo", "Alle Fahrzeuge dieses Typs löschen", "Удалить весь транспорт этого типа", "Poista kaikki tämän tyypin ajoneuvot");
            AddRest("tuningRemoveAll", "Eliminar todos los vehículos", "Alle Fahrzeuge löschen", "Удалить весь транспорт", "Poista kaikki ajoneuvot");
            AddRest("ttTuningRemoveType", "Elimina todos los vehículos de este tipo, en circulación o aparcados.", "Löscht alle Fahrzeuge dieses Typs, fahrend oder geparkt.", "Удаляет весь транспорт этого типа — на дороге и припаркованный.", "Poista kaikki tämän tyypin ajoneuvot, liikkuvat ja pysäköidyt.");
            AddRest("ttTuningRemoveAll", "Elimina todos los vehículos en circulación o aparcados del mapa.", "Löscht alle fahrenden oder geparkten Fahrzeuge auf der Karte.", "Удаляет весь транспорт на карте — на дороге и припаркованный.", "Poista kaikki liikkuvat ja pysäköidyt ajoneuvot kartalta.");
        }

        private static void Add(string key,
            string zh, string en, string es, string fr, string de, string ru, string ja, string fi, string zht)
        {
            Table[key] = new Dictionary<string, string>(9)
            {
                { "zh", zh }, { "en", en }, { "es", es }, { "fr", fr },
                { "de", de }, { "ru", ru }, { "ja", ja }, { "fi", fi },
                { "zht", zht }
            };
        }

        private static void AddShort(string key, string zh, string en, string zht)
        {
            Table[key] = new Dictionary<string, string>(3)
            {
                { "zh", zh }, { "en", en }, { "zht", zht }
            };
        }

        /// <summary>
        /// Append French/Japanese text to a key created by AddShort. Those keys
        /// only carry zh/en/zht, so fr/ja used to fall back to English while
        /// Traditional Chinese worked — the exact symptom the user reported.
        /// Does not touch the existing zh/en/zht values.
        /// </summary>
        private static void AddFrJa(string key, string fr, string ja)
        {
            Dictionary<string, string> row;
            if (!Table.TryGetValue(key, out row))
            {
                row = new Dictionary<string, string>(9);
                Table[key] = row;
            }
            row["fr"] = fr;
            row["ja"] = ja;
        }

        /// <summary>
        /// Append Spanish / German / Russian / Finnish text to a key created
        /// by AddShort (which only carries zh/en/zht). Together with AddFrJa
        /// this makes every tuning-panel key a complete 9-language entry, so
        /// no language silently falls back to English any more. Never touches
        /// the existing zh/en/zht values.
        /// </summary>
        private static void AddRest(string key, string es, string de, string ru, string fi)
        {
            Dictionary<string, string> row;
            if (!Table.TryGetValue(key, out row))
            {
                row = new Dictionary<string, string>(9);
                Table[key] = row;
            }
            row["es"] = es;
            row["de"] = de;
            row["ru"] = ru;
            row["fi"] = fi;
        }

        public static void Init()
        {
            int pref = ModSettings.language;
            _lang = CodeFor(pref);
            if (pref == Auto)
            {
                try { _lang = MapGameLanguage(LocaleManager.instance.language); }
                catch { _lang = "en"; }
            }
            _inited = true;
        }

        private static string CodeFor(int pref)
        {
            switch (pref)
            {
                case Chinese: return "zh";
                case ChineseTraditional: return "zht";
                case Spanish: return "es";
                case French: return "fr";
                case German: return "de";
                case Russian: return "ru";
                case Japanese: return "ja";
                case Finnish: return "fi";
                default: return "en";
            }
        }

        private static string MapGameLanguage(string g)
        {
            if (string.IsNullOrEmpty(g)) return "en";
            g = g.ToLowerInvariant();
            if (g.StartsWith("zh"))
            {
                // Traditional Chinese locale tags: zh-TW, zh-HK, zh-Hant,
                // or the old "traditionalchinese" id used by some games.
                if (g.Contains("tw") || g.Contains("hk") ||
                    g.Contains("hant") || g.Contains("traditional")) return "zht";
                return "zh";
            }
            if (g.StartsWith("es")) return "es";
            if (g.StartsWith("fr")) return "fr";
            if (g.StartsWith("de")) return "de";
            if (g.StartsWith("ru")) return "ru";
            if (g.StartsWith("ja") || g.StartsWith("jp")) return "ja";
            if (g.StartsWith("fi")) return "fi";
            return "en";
        }

        public static void SetLanguage(int preference)
        {
            ModSettings.language = preference;
            Init();
            if (LanguageChanged != null)
            {
                try { LanguageChanged(); }
                catch (Exception e) { UnityEngine.Debug.LogWarning("[RVM] language refresh failed: " + e.Message); }
            }
        }

        public static string Get(string key)
        {
            if (!_inited) Init();
            Dictionary<string, string> row;
            if (!Table.TryGetValue(key, out row)) return key;
            string v;
            if (row.TryGetValue(_lang, out v) && !string.IsNullOrEmpty(v)) return TrimTip(key, v);
            if (row.TryGetValue("en", out v) && !string.IsNullOrEmpty(v)) return TrimTip(key, v);
            return key;
        }

        /// <summary>
        /// Tooltips are short hints, not sentences: the user asked that they
        /// contain no full stops. Applied here so all nine languages are
        /// covered at once. The dot in filenames such as RVM_VehicleTuning.xml
        /// is NOT a sentence stop — only ". " (dot + space), a trailing dot,
        /// and the CJK "。" are removed.
        /// </summary>
        private static string TrimTip(string key, string value)
        {
            if (string.IsNullOrEmpty(value) || key == null || !key.StartsWith("tt", StringComparison.Ordinal))
                return value;
            string v = value.Replace("。", string.Empty).Replace(". ", " ");
            return v.TrimEnd('.', ' ', '\r', '\n');
        }

        public static bool IsChinese { get { return _lang == "zh" || _lang == "zht"; } }

        /// <summary>Current resolved language code (zh/en/es/fr/de/ru/ja/fi/zht).
        /// Used by the vehicle-name localizer so the tuning panel's bottom
        /// name row can show translated vehicle types in the active language.
        /// </summary>
        public static string Code
        {
            get
            {
                if (!_inited) Init();
                return _lang;
            }
        }
    }

        public static class ModInfo
        {
            public const string Version = "1.2.0";
        }
}
