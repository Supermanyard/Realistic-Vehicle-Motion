using System;
using System.Text.RegularExpressions;

namespace SmoothTurn
{
    /// <summary>
    /// Translates the vehicle name shown at the BOTTOM of the right-hand
    /// tuning panel into the active interface language (v1.0.13).
    ///
    /// Design notes (important — read before editing):
    ///  - The game only localises titles for built-in assets. Workshop
    ///    vehicles ("904835322.Tesla Model S 2016 LAPD_Data") have no
    ///    VEHICLE_TITLE, so they always appear in English.
    ///  - We therefore translate the VEHICLE TYPE / USAGE words only and
    ///    keep brands, model numbers and Steam ids as-is. The user asked
    ///    for a best-effort translation and explicitly accepts that some
    ///    workshop names are odd; translating a brand would be worse.
    ///  - Only the right panel's bottom name row uses this. The LEFT list
    ///    keeps the original name so sorting/search still work predictably.
    ///  - Longer phrases are replaced first ("Fire Truck" before "Truck").
    ///    Matching is case-insensitive on whole words so "van" in
    ///    "hotdog-van" is caught while "Carla" is not turned into a car.
    /// </summary>
    public static class VehicleNameLocalizer
    {
        // index: 0=en 1=zh 2=es 3=fr 4=de 5=ru 6=ja 7=fi 8=zht
        private static readonly string[] Codes =
            { "en", "zh", "es", "fr", "de", "ru", "ja", "fi", "zht" };

        // Each row: canonical English phrase + 9 translations in Codes order.
        private static readonly string[][] Words =
        {
            // emergency / services
            new[]{ "Ambulance", "救护车", "Ambulancia", "Ambulance", "Krankenwagen", "Скорая помощь", "救急車", "Ambulanssi", "救護車" },
            new[]{ "Fire Truck", "消防车", "Camión de bomberos", "Camion de pompiers", "Feuerwehrwagen", "Пожарный грузовик", "消防車", "Paloauto", "消防車" },
            new[]{ "Fire Engine", "消防车", "Camión de bomberos", "Fourgon pompiers", "Feuerwehr", "Пожарная машина", "消防車", "Paloauto", "消防車" },
            new[]{ "Fire", "消防", "Bomberos", "Pompiers", "Feuerwehr", "Пожарные", "消防", "Palo", "消防" },
            new[]{ "Police", "警车", "Policía", "Police", "Polizei", "Полиция", "パトカー", "Poliisi", "警車" },
            new[]{ "Patrol", "巡逻车", "Patrulla", "Patrouille", "Streifenwagen", "Патруль", "パトロール車", "Partio", "巡邏車" },
            new[]{ "Sheriff", "警长车", "Alguacil", "Sheriff", "Sheriff", "Шериф", "保安官車", "Sheriff", "警長車" },
            new[]{ "SWAT", "特警车", "SWAT", "SWAT", "SWAT", "СВТ", "特殊部隊車", "SWAT", "特警車" },
            new[]{ "Rescue", "救援车", "Rescate", "Sauvetage", "Rettung", "Спасение", "救助車", "Pelastus", "救援車" },
            new[]{ "Emergency", "应急车", "Emergencia", "Urgence", "Notfall", "Аварийная", "緊急車", "Hätä", "應急車" },
            new[]{ "Security", "安保车", "Seguridad", "Sécurité", "Sicherheit", "Охрана", "警備車", "Turvallisuus", "安保車" },
            new[]{ "Prison", "囚车", "Cárcel", "Prison", "Gefängnis", "Тюрьма", "護送車", "Vankila", "囚車" },
            // public transport / commercial
            new[]{ "School Bus", "校车", "Autobús escolar", "Bus scolaire", "Schulbus", "Школьный автобус", "スクールバス", "Koulubussi", "校車" },
            new[]{ "Tourist Bus", "旅游巴士", "Autobús turístico", "Bus touristique", "Reisebus", "Туристический автобус", "観光バス", "Turistibussi", "旅遊巴士" },
            new[]{ "Bus", "公交车", "Autobús", "Bus", "Bus", "Автобус", "バス", "Bussi", "巴士" },
            new[]{ "Coach", "长途客车", "Autocar", "Autocar", "Reisebus", "Междугородний автобус", "長距離バス", "Linja-auto", "長途客車" },
            new[]{ "Taxi", "出租车", "Taxi", "Taxi", "Taxi", "Такси", "タクシー", "Taksi", "計程車" },
            new[]{ "Delivery", "配送车", "Reparto", "Livraison", "Lieferung", "Доставка", "配送車", "Jakelu", "配送車" },
            new[]{ "Postal", "邮政车", "Postal", "Postal", "Post", "Почта", "郵便車", "Posti", "郵政車" },
            new[]{ "Mail", "邮政车", "Correo", "Courrier", "Post", "Почта", "郵便車", "Posti", "郵政車" },
            new[]{ "Garbage", "垃圾车", "Basura", "Poubelle", "Müll", "Мусор", "ゴミ収集車", "Roska", "垃圾車" },
            new[]{ "Refuse", "垃圾车", "Residuos", "Déchets", "Abfall", "Отходы", "廃棄物車", "Jäte", "垃圾車" },
            new[]{ "Recycling", "回收车", "Reciclaje", "Recyclage", "Recycling", "Переработка", "リサイクル車", "Kierrätys", "回收車" },
            new[]{ "Hearse", "灵车", "Fúnebre", "Corbillard", "Leichenwagen", "Катафалк", "霊柩車", "Ruumisauto", "靈車" },
            new[]{ "Limousine", "豪华轿车", "Limusina", "Limousine", "Limousine", "Лимузин", "リムジン", "Limusiini", "豪華轎車" },
            // heavy / industry
            new[]{ "Dump Truck", "自卸卡车", "Volquete", "Camion benne", "Kipper", "Самосвал", "ダンプトラック", "Kippiauto", "自卸卡車" },
            new[]{ "Cement Mixer", "水泥搅拌车", "Hormigonera", "Camion malaxeur", "Betonmischer", "Бетономешалка", "セメントミキサー", "Betoninsekoittaja", "水泥攪拌車" },
            new[]{ "Concrete", "混凝土车", "Hormigón", "Béton", "Beton", "Бетон", "コンクリート車", "Betoni", "混凝土車" },
            new[]{ "Flatbed", "平板车", "Plataforma", "Plateau", "Pritsche", "Платформа", "フラットベッド", "Lavamauto", "平板車" },
            new[]{ "Tanker", "油罐车", "Cisterna", "Citerne", "Tankwagen", "Цистерна", "タンクローリー", "Säiliöauto", "油罐車" },
            new[]{ "Semi Trailer", "半挂车", "Semirremolque", "Semi-remorque", "Sattelanhänger", "Полуприцеп", "セミトレーラー", "Puoliperävaunu", "半掛車" },
            new[]{ "Trailer", "挂车", "Remolque", "Remorque", "Anhänger", "Прицеп", "トレーラー", "Perävaunu", "掛車" },
            new[]{ "Tractor", "牵引车", "Tractora", "Tracteur", "Zugmaschine", "Тягач", "トラクター", "Veturi", "拖拉機" },
            new[]{ "Crane", "吊车", "Grúa", "Grue", "Kran", "Кран", "クレーン", "Nosturi", "吊車" },
            new[]{ "Excavator", "挖掘机", "Excavadora", "Pelleteuse", "Bagger", "Экскаватор", "ショベル", "Kaivinkone", "挖掘機" },
            new[]{ "Logging", "伐木车", "Maderero", "Forestier", "Holzfahrzeug", "Лесовоз", "林業車", "Metsäauto", "伐木車" },
            new[]{ "Forestry", "林业车", "Forestal", "Sylvicole", "Forstfahrzeug", "Лесное хозяйство", "林業車", "Metsätalous", "林業車" },
            new[]{ "Mining", "采矿车", "Minería", "Exploitation minière", "Bergbau", "Горнодобыча", "採鉱車", "Kaivostoiminta", "採礦車" },
            new[]{ "Ore", "矿石", "Mineral", "Minerai", "Erz", "Руда", "鉱石", "Malmi", "礦石" },
            new[]{ "Oil", "石油", "Petróleo", "Pétrole", "Öl", "Нефть", "石油", "Öljy", "石油" },
            new[]{ "Snow Plow", "除雪车", "Quitanieves", "Chasse-neige", "Schneepflug", "Снегоуборщик", "除雪車", "Lumiaura", "除雪車" },
            new[]{ "Sweeper", "清扫车", "Barredora", "Balayeuse", "Kehrmaschine", "Подметальная машина", "清掃車", "Katuharja", "清掃車" },
            new[]{ "Truck", "卡车", "Camión", "Camion", "LKW", "Грузовик", "トラック", "Kuorma-auto", "卡車" },
            // light vehicles
            new[]{ "Pickup", "皮卡", "Pick-up", "Pick-up", "Pickup", "Пикап", "ピックアップ", "Pickup", "皮卡" },
            new[]{ "Hatchback", "两厢车", "Hatchback", "Citadine", "Schrägheck", "Хэтчбек", "ハッチバック", "Hatchback", "兩廂車" },
            new[]{ "Convertible", "敞篷车", "Descapotable", "Cabriolet", "Cabrio", "Кабриолет", "オープンカー", "Avokattoinen", "敞篷車" },
            new[]{ "Sports", "跑车", "Deportivo", "Sportif", "Sportwagen", "Спортивный", "スポーツカー", "Urheiluauto", "跑車" },
            new[]{ "Sedan", "轿车", "Sedán", "Berline", "Limousine", "Седан", "セダン", "Sedan", "轎車" },
            new[]{ "Wagon", "旅行车", "Familiar", "Break", "Kombi", "Универсал", "ワゴン", "Farmari", "旅行車" },
            new[]{ "SUV", "越野车", "SUV", "SUV", "Geländewagen", "Внедорожник", "SUV", "Maastoauto", "越野車" },
            new[]{ "Jeep", "吉普车", "Jeep", "Jeep", "Geländewagen", "Джип", "ジープ", "Maastoauto", "吉普車" },
            new[]{ "Motorcycle", "摩托车", "Motocicleta", "Moto", "Motorrad", "Мотоцикл", "バイク", "Moottoripyörä", "摩托車" },
            new[]{ "Van", "厢式货车", "Furgoneta", "Fourgon", "Transporter", "Фургон", "バン", "Pakettiauto", "廂型貨車" },
            new[]{ "Car", "轿车", "Coche", "Voiture", "Auto", "Автомобиль", "乗用車", "Auto", "轎車" },
            // aircraft / rail / water (RVM tunes these too)
            new[]{ "Helicopter", "直升机", "Helicóptero", "Hélicoptère", "Hubschrauber", "Вертолёт", "ヘリコプター", "Helikopteri", "直升機" },
            new[]{ "Airplane", "飞机", "Avión", "Avion", "Flugzeug", "Самолёт", "飛行機", "Lentokone", "飛機" },
            new[]{ "Aircraft", "飞机", "Aeronave", "Aéronef", "Flugzeug", "Летательный аппарат", "航空機", "Ilma-alus", "飛機" },
            new[]{ "Blimp", "飞艇", "Dirigible", "Dirigeable", "Zeppelin", "Дирижабль", "飛行船", "Ilmapallo", "飛艇" },
            new[]{ "Balloon", "热气球", "Globo", "Ballon", "Ballon", "Воздушный шар", "気球", "Ilmapallo", "熱氣球" },
            new[]{ "Rocket", "火箭", "Cohete", "Fusée", "Rakete", "Ракета", "ロケット", "Raketti", "火箭" },
            new[]{ "Train", "火车", "Tren", "Train", "Zug", "Поезд", "列車", "Juna", "火車" },
            new[]{ "Metro", "地铁", "Metro", "Métro", "U-Bahn", "Метро", "地下鉄", "Metro", "地鐵" },
            new[]{ "Tram", "有轨电车", "Tranvía", "Tramway", "Straßenbahn", "Трамвай", "路面電車", "Raitiovaunu", "電車" },
            new[]{ "Ship", "轮船", "Barco", "Navire", "Schiff", "Корабль", "船", "Laiva", "輪船" },
            new[]{ "Boat", "船", "Barco", "Bateau", "Boot", "Лодка", "ボート", "Vene", "船" },
            new[]{ "Red Cross", "红十字会", "Cruz Roja", "Croix-Rouge", "Rotes Kreuz", "Красный Крест", "赤十字", "Punainen Risti", "紅十字會" },
            new[]{ "LAPD", "洛杉矶警局", "LAPD", "LAPD", "LAPD", "LAPD", "ロス市警", "LAPD", "洛杉磯警局" },
            new[]{ "LASD", "洛杉矶县警局", "LASD", "LASD", "LASD", "LASD", "ロス郡警", "LASD", "洛杉磯縣警局" },
            new[]{ "CHP", "加州公路巡警", "CHP", "CHP", "CHP", "CHP", "カリフォルニア州公路巡警", "CHP", "加州公路巡警" },
            new[]{ "AMR", "美国医疗救援", "AMR", "AMR", "AMR", "AMR", "AMR", "AMR", "美國醫療救援" },
            new[]{ "USPS", "美国邮政", "USPS", "USPS", "USPS", "USPS", "USPS", "USPS", "美國郵政" },
            new[]{ "FedEx", "联邦快递", "FedEx", "FedEx", "FedEx", "FedEx", "フェデックス", "FedEx", "聯邦快遞" },
            new[]{ "UPS", "联合包裹", "UPS", "UPS", "UPS", "UPS", "UPS", "UPS", "聯合包裹" },
            new[]{ "Amazon", "亚马逊", "Amazon", "Amazon", "Amazon", "Amazon", "アマゾン", "Amazon", "亞馬遜" },
            new[]{ "US", "美国", "EE.UU.", "États-Unis", "USA", "США", "アメリカ", "USA", "美國" },
            new[]{ "Beijing Subway", "北京地铁", "Metro de Pekín", "Métro de Pékin", "U-Bahn Peking", "Пекинское метро", "北京地下鉄", "Pekingin metro", "北京地鐵" },
            new[]{ "Airport", "机场", "Aeropuerto", "Aéroport", "Flughafen", "Аэропорт", "空港", "Lentoasema", "機場" },
            new[]{ "Coroner", "法医", "Forense", "Médecin légiste", "Gerichtsmediziner", "Коронер", "検視官", "Oikeuslääkäri", "法醫" },
            new[]{ "Intermodal", "多式联运", "Intermodal", "Intermodal", "Intermodal", "Интермодал", "インターモーダル", "Intermodaali", "多式聯運" },
            new[]{ "Container", "集装箱", "Contenedor", "Conteneur", "Container", "Контейнер", "コンテナ", "Kontti", "集裝箱" },
            new[]{ "Hopper", "漏斗车", "Tolva", "Trémie", "Trichter", "Хоппер", "ホッパー", "Suppilo", "漏斗車" },
            new[]{ "Commuter", "通勤", "Cercanías", "Banlieue", "Pendler", "Пригородный", "通勤", "Työmatka", "通勤" },
            new[]{ "Articulated", "铰接", "Articulado", "Articulé", "Gelenk", "Сочленённый", "連節", "Nivelöity", "鉸接" },
            new[]{ "Biofuel", "生物燃料", "Biocombustible", "Biocarburant", "Biokraftstoff", "Биотопливо", "バイオ燃料", "Biopolttoaine", "生物燃料" },
            new[]{ "Engine", "机车", "Motor", "Moteur", "Lokomotive", "Локомотив", "機関車", "Veturi", "機車" },
            new[]{ "Passenger", "客运", "Pasajeros", "Passagers", "Passagiere", "Пассажирский", "旅客", "Matkustaja", "客運" },
            new[]{ "Mixed", "混合", "Mixto", "Mixte", "Gemischt", "Смешанный", "混合", "Seka", "混合" },
            new[]{ "Long", "长编组", "Largo", "Long", "Lang", "Длинный", "長編成", "Pitkä", "長編組" },
            new[]{ "Short", "短编组", "Corto", "Court", "Kurz", "Короткий", "短編成", "Lyhyt", "短編組" },
            new[]{ "Empty", "空车", "Vacío", "Vide", "Leer", "Пустой", "空車", "Tyhjä", "空車" },
            new[]{ "Float", "水上", "Flotante", "Flottant", "Schwimm", "На плаву", "水上", "Kelluva", "水上" },
            new[]{ "Medium", "中型", "Mediano", "Moyen", "Mittel", "Средний", "中型", "Keskikokoinen", "中型" },
            new[]{ "Large", "大型", "Grande", "Grand", "Groß", "Большой", "大型", "Suuri", "大型" },
            new[]{ "Small", "小型", "Pequeño", "Petit", "Klein", "Малый", "小型", "Pieni", "小型" },
            new[]{ "Class", "型", "Clase", "Classe", "Klasse", "Класс", "形", "Luokka", "型" },
            new[]{ "Cars", "节", "Coches", "Voitures", "Wagen", "Вагоны", "両", "Vaunut", "節" },
            new[]{ "Lorry", "卡车", "Camión", "Camion", "LKW", "Грузовик", "トラック", "Kuorma-auto", "卡車" },
            new[]{ "Medical", "医疗", "Médico", "Médical", "Medizinisch", "Медицинский", "医療", "Lääketieteellinen", "醫療" },
            new[]{ "Medivac", "医疗后送", "Evacuación médica", "Évacuation médicale", "Medizinische Evakuierung", "Медицинская эвакуация", "医療輸送", "Lääketieteellinen evakuointi", "醫療後送" },
            new[]{ "Undercover", "便衣", "Encubierto", "Infiltré", "Tarn", "Переодетый", "潜入", "Peitetarkkailu", "便衣" },
            new[]{ "Command", "指挥", "Mando", "Commandement", "Kommando", "Командный", "指揮", "Komento", "指揮" },
            new[]{ "Express", "特快", "Expreso", "Express", "Express", "Экспресс", "特急", "Pikajuna", "特快" },
            new[]{ "Rail", "铁路", "Ferrocarril", "Ferroviaire", "Schiene", "Железнодорожный", "鉄道", "Rautatie", "鐵路" },
            new[]{ "Freight", "货运", "Carga", "Fret", "Fracht", "Грузовой", "貨物", "Rahti", "貨運" },
            new[]{ "Coal", "煤炭", "Carbón", "Charbon", "Kohle", "Уголь", "石炭", "Hiili", "煤炭" },
            new[]{ "Timber", "木材", "Madera", "Bois", "Holz", "Лес", "木材", "Puu", "木材" },
            new[]{ "Tank", "罐车", "Tanque", "Citerne", "Tank", "Цистерна", "タンク", "Säiliö", "罐車" },
            new[]{ "Recovery", "清障", "Recuperación", "Récupération", "Bergung", "Эвакуатор", "レッカー", "Pelastus", "清障" },
            new[]{ "Forwarder", "集材机", "Forwarder", "Débardeur", "Forwarder", "Форвардер", "フォワーダー", "Metsätraktori", "集材機" },
            new[]{ "Subway", "地铁", "Metro", "Métro", "U-Bahn", "Метро", "地下鉄", "Metro", "地鐵" },
            new[]{ "Monorail", "单轨", "Monorriel", "Monorail", "Einschienenbahn", "Монорельс", "モノレール", "Monorail", "單軌" },
            new[]{ "Cable Car", "缆车", "Telecabina", "Téléphérique", "Seilbahn", "Канатная дорога", "ケーブルカー", "Köysirata", "纜車" },
            new[]{ "Trolley", "无轨电车", "Trolebús", "Trolleybus", "Oberleitungsbus", "Троллейбус", "トロリーバス", "Trolleybussi", "無軌電車" },
            new[]{ "Trolleybus", "无轨电车", "Trolebús", "Trolleybus", "Oberleitungsbus", "Троллейбус", "トロリーバス", "Trolleybussi", "無軌電車" },
            new[]{ "DoubleDecker", "双层", "Doble piso", "À deux étages", "Doppeldecker", "Двухэтажный", "二階建て", "Kaksikerroksinen", "雙層" },
            new[]{ "Drone", "无人机", "Dron", "Drone", "Drohne", "Дрон", "ドローン", "Drooni", "無人機" },
            new[]{ "Plane", "飞机", "Avión", "Avion", "Flugzeug", "Самолёт", "飛行機", "Lentokone", "飛機" },
            new[]{ "Carrier Rocket", "运载火箭", "Cohete portador", "Fusée porteuse", "Trägerrakete", "Ракета-носитель", "打上げロケット", "Kantoraketti", "運載火箭" },
            new[]{ "Meteor", "流星", "Meteoro", "Météore", "Meteor", "Метеор", "流星", "Meteori", "流星" },
            new[]{ "Ferry", "渡轮", "Ferry", "Ferry", "Fähre", "Паром", "フェリー", "Lautta", "渡輪" },
            new[]{ "Fishing Boat", "渔船", "Barco pesquero", "Bateau de pêche", "Fischerboot", "Рыболовное судно", "漁船", "Kalastajavene", "漁船" },
            new[]{ "Engineering", "工程", "Ingeniería", "Ingénierie", "Technik", "Инженерный", "エンジニアリング", "Insinööri", "工程" },
            new[]{ "Construction", "工程", "Construcción", "Construction", "Baugewerbe", "Строительный", "建設", "Rakennus", "工程" },
            new[]{ "Farm", "农业", "Granja", "Ferme", "Bauernhof", "Ферма", "農場", "Maatila", "農業" },
            new[]{ "Livestock", "牲畜", "Ganado", "Bétail", "Vieh", "Скот", "家畜", "Karja", "牲畜" },
            new[]{ "Car Transporter", "运车车", "Transportador de coches", "Transporteur de voitures", "Autotransporter", "Автовоз", "自動車運搬車", "Autonkuljetus", "運車車" },
            new[]{ "Step Van", "厢式货车", "Furgón", "Fourgon", "Kastenwagen", "Фургон", "ステップバン", "Pakettiauto", "廂型貨車" },
            new[]{ "Bomb", "排爆", "Bomba", "Bombe", "Bombe", "Бомба", "爆弾", "Pommi", "排爆" },
            new[]{ "Slick", "无标识", "Liso", "Lisse", "Glatt", "Гладкий", "無地", "Sileä", "無標識" },
            new[]{ "Vehicle", "车辆", "Vehículo", "Véhicule", "Fahrzeug", "Автомобиль", "車両", "Ajoneuvo", "車輛" },
            new[]{ "Airport Train", "机场列车", "Tren del aeropuerto", "Train de l'aéroport", "Flughafenzug", "Аэроэкспресс", "空港列車", "Lentoasemajuna", "機場列車" },
            new[]{ "Grain", "粮食", "Grano", "Céréales", "Getreide", "Зерно", "穀物", "Vilja", "糧食" },
            new[]{ "Cement", "水泥", "Cemento", "Ciment", "Zement", "Цемент", "セメント", "Sementti", "水泥" },
            new[]{ "Animal", "动物", "Animal", "Animal", "Tier", "Животное", "動物", "Eläin", "動物" },
            new[]{ "Food", "食品", "Comida", "Alimentation", "Lebensmittel", "Продукты", "食品", "Ruoka", "食品" },
            new[]{ "Delivery Van", "配送车", "Furgón de reparto", "Fourgon de livraison", "Lieferwagen", "Доставка", "配送バン", "Jakelupaketti", "配送車" },
            new[]{ "Trailer", "挂车", "Remolque", "Remorque", "Anhänger", "Прицеп", "トレーラー", "Perävaunu", "掛車" },
            new[]{ "Ford", "福特", "Ford", "Ford", "Ford", "Форд", "フォード", "Ford", "福特" },
            new[]{ "Chevrolet", "雪佛兰", "Chevrolet", "Chevrolet", "Chevrolet", "Шевроле", "シボレー", "Chevrolet", "雪佛蘭" },
            new[]{ "Chevy", "雪佛兰", "Chevy", "Chevy", "Chevy", "Шевроле", "シボレー", "Chevy", "雪佛蘭" },
            new[]{ "Toyota", "丰田", "Toyota", "Toyota", "Toyota", "Тойота", "トヨタ", "Toyota", "豐田" },
            new[]{ "Honda", "本田", "Honda", "Honda", "Honda", "Хонда", "ホンダ", "Honda", "本田" },
            new[]{ "Nissan", "日产", "Nissan", "Nissan", "Nissan", "Ниссан", "日産", "Nissan", "日產" },
            new[]{ "Mercedes", "奔驰", "Mercedes", "Mercedes", "Mercedes", "Мерседес", "メルセデス", "Mercedes", "奔馳" },
            new[]{ "Benz", "奔驰", "Benz", "Benz", "Benz", "Мерседес", "メルセデス", "Benz", "奔馳" },
            new[]{ "BMW", "宝马", "BMW", "BMW", "BMW", "BMW", "BMW", "BMW", "寶馬" },
            new[]{ "Audi", "奥迪", "Audi", "Audi", "Audi", "Ауди", "アウディ", "Audi", "奧迪" },
            new[]{ "Volvo", "沃尔沃", "Volvo", "Volvo", "Volvo", "Вольво", "ボルボ", "Volvo", "沃爾沃" },
            new[]{ "Volkswagen", "大众", "Volkswagen", "Volkswagen", "Volkswagen", "Фольксваген", "フォルクスワーゲン", "Volkswagen", "大眾" },
            new[]{ "VW", "大众", "VW", "VW", "VW", "Фольксваген", "フォルクスワーゲン", "VW", "大眾" },
            new[]{ "Tesla", "特斯拉", "Tesla", "Tesla", "Tesla", "Тесла", "テスラ", "Tesla", "特斯拉" },
            new[]{ "Dodge", "道奇", "Dodge", "Dodge", "Dodge", "Додж", "ダッジ", "Dodge", "道奇" },
            new[]{ "Subaru", "斯巴鲁", "Subaru", "Subaru", "Subaru", "Субару", "スバル", "Subaru", "速霸陸" },
            new[]{ "Kia", "起亚", "Kia", "Kia", "Kia", "Киа", "キア", "Kia", "起亞" },
            new[]{ "Hyundai", "现代", "Hyundai", "Hyundai", "Hyundai", "Хёндэ", "ヒュンダイ", "Hyundai", "現代" },
            new[]{ "Mazda", "马自达", "Mazda", "Mazda", "Mazda", "Мазда", "マツダ", "Mazda", "萬事得" },
            new[]{ "Lexus", "雷克萨斯", "Lexus", "Lexus", "Lexus", "Лексус", "レクサス", "Lexus", "凌志" },
            new[]{ "Porsche", "保时捷", "Porsche", "Porsche", "Porsche", "Порше", "ポルシェ", "Porsche", "保時捷" },
            new[]{ "Ferrari", "法拉利", "Ferrari", "Ferrari", "Ferrari", "Феррари", "フェラーリ", "Ferrari", "法拉利" },
            new[]{ "Lamborghini", "兰博基尼", "Lamborghini", "Lamborghini", "Lamborghini", "Ламборгини", "ランボルギーニ", "Lamborghini", "藍寶堅尼" },
            new[]{ "Bugatti", "布加迪", "Bugatti", "Bugatti", "Bugatti", "Бугатти", "ブガッティ", "Bugatti", "布加迪" },
            new[]{ "Maserati", "玛莎拉蒂", "Maserati", "Maserati", "Maserati", "Мазерати", "マセラティ", "Maserati", "瑪莎拉蒂" },
            new[]{ "Aston Martin", "阿斯顿马丁", "Aston Martin", "Aston Martin", "Aston Martin", "Астон Мартин", "アストンマーティン", "Aston Martin", "奧斯頓馬丁" },
            new[]{ "Rolls-Royce", "劳斯莱斯", "Rolls-Royce", "Rolls-Royce", "Rolls-Royce", "Роллс-Ройс", "ロールスロイス", "Rolls-Royce", "勞斯萊斯" },
            new[]{ "Rolls Royce", "劳斯莱斯", "Rolls Royce", "Rolls Royce", "Rolls Royce", "Роллс-Ройс", "ロールスロイス", "Rolls Royce", "勞斯萊斯" },
            new[]{ "Bentley", "宾利", "Bentley", "Bentley", "Bentley", "Бентли", "ベントレー", "Bentley", "賓利" },
            new[]{ "Lotus", "莲花", "Lotus", "Lotus", "Lotus", "Лотус", "ロータス", "Lotus", "蓮花" },
            new[]{ "Maybach", "迈巴赫", "Maybach", "Maybach", "Maybach", "Майбах", "マイバッハ", "Maybach", "邁巴赫" },
            new[]{ "Polestar", "极星", "Polestar", "Polestar", "Polestar", "Полстар", "ポールスター", "Polestar", "極星" },
            new[]{ "Rivian", "里维安", "Rivian", "Rivian", "Rivian", "Ривиан", "リビアン", "Rivian", "里維安" },
            new[]{ "International", "万国", "International", "International", "International", "Интернешнл", "インターナショナル", "International", "萬國" },
            new[]{ "Peterbilt", "彼得比尔特", "Peterbilt", "Peterbilt", "Peterbilt", "Петербилт", "ピータービルト", "Peterbilt", "彼得比爾特" },
            new[]{ "Freightliner", "福莱纳", "Freightliner", "Freightliner", "Freightliner", "Фреightliner", "フレイトライナー", "Freightliner", "福萊納" },
            new[]{ "Hino", "日野", "Hino", "Hino", "Hino", "Хино", "ヒノ", "Hino", "日野" },
            new[]{ "Isuzu", "五十铃", "Isuzu", "Isuzu", "Isuzu", "Исузу", "いすゞ", "Isuzu", "五十鈴" },
            new[]{ "Scania", "斯堪尼亚", "Scania", "Scania", "Scania", "Скания", "スカニア", "Scania", "斯堪尼亞" },
            new[]{ "Iveco", "依维柯", "Iveco", "Iveco", "Iveco", "Ивеко", "イヴェコ", "Iveco", "依維柯" },
            new[]{ "Pierce", "皮尔斯", "Pierce", "Pierce", "Pierce", "Пирс", "ピアス", "Pierce", "皮爾斯" },
            new[]{ "FIAT", "菲亚特", "FIAT", "FIAT", "FIAT", "Фиат", "フィアット", "FIAT", "飛雅特" },
            new[]{ "GMC", "通用", "GMC", "GMC", "GMC", "GMC", "GMC", "GMC", "通用" },
            new[]{ "Workhorse", "工作马", "Workhorse", "Workhorse", "Workhorse", "Уоркхорс", "ワークホース", "Workhorse", "工作馬" },
            new[]{ "MCI", "客车", "MCI", "MCI", "MCI", "MCI", "MCI", "MCI", "客車" },
            new[]{ "Mercedes-AMG", "奔驰AMG", "Mercedes-AMG", "Mercedes-AMG", "Mercedes-AMG", "Мерседес-AMG", "メルセデスAMG", "Mercedes-AMG", "奔馳AMG" },
            new[]{ "Mercedes-Benz", "奔驰", "Mercedes-Benz", "Mercedes-Benz", "Mercedes-Benz", "Мерседес-Бенц", "メルセデス・ベンツ", "Mercedes-Benz", "奔馳" },
            new[]{ "Crown Victoria", "皇冠维多利亚", "Crown Victoria", "Crown Victoria", "Crown Victoria", "Краун Виктория", "クラウン ビクトリア", "Crown Victoria", "皇冠維多利亞" },
            new[]{ "CVPI", "皇冠维多利亚警车", "CVPI", "CVPI", "CVPI", "CVPI", "CVPI", "CVPI", "皇冠維多利亞警車" },
            new[]{ "Tahoe", "太浩", "Tahoe", "Tahoe", "Tahoe", "Тахо", "タホ", "Tahoe", "太浩" },
            new[]{ "Suburban", "萨博班", "Suburban", "Suburban", "Suburban", "Субурбан", "サバーバン", "Suburban", "薩博班" },
            new[]{ "Silverado", "西尔维拉多", "Silverado", "Silverado", "Silverado", "Сильверадо", "シルバラード", "Silverado", "西爾維拉多" },
            new[]{ "Impala", "英帕拉", "Impala", "Impala", "Impala", "Импала", "インパラ", "Impala", "英帕拉" },
            new[]{ "Camaro", "科迈罗", "Camaro", "Camaro", "Camaro", "Камаро", "カマロ", "Camaro", "科邁羅" },
            new[]{ "Corvette", "科尔维特", "Corvette", "Corvette", "Corvette", "Корвет", "コルベット", "Corvette", "科爾維特" },
            new[]{ "Explorer", "探险者", "Explorer", "Explorer", "Explorer", "Эксплорер", "エクスプローラー", "Explorer", "探險者" },
            new[]{ "Taurus", "金牛座", "Taurus", "Taurus", "Taurus", "Таурус", "トーラス", "Taurus", "金牛座" },
            new[]{ "Fusion", "蒙迪欧", "Fusion", "Fusion", "Fusion", "Фьюжн", "フュージョン", "Fusion", "蒙迪歐" },
            new[]{ "Escape", "翼虎", "Escape", "Escape", "Escape", "Эскейп", "エスケープ", "Escape", "翼虎" },
            new[]{ "Transit", "全顺", "Transit", "Transit", "Transit", "Транзит", "トランジット", "Transit", "全順" },
            new[]{ "Savana", "萨瓦纳", "Savana", "Savana", "Savana", "Савана", "サバーナ", "Savana", "薩瓦納" },
            new[]{ "Prius", "普锐斯", "Prius", "Prius", "Prius", "Приус", "プリウス", "Prius", "普銳斯" },
            new[]{ "Corolla", "卡罗拉", "Corolla", "Corolla", "Corolla", "Королла", "カローラ", "Corolla", "卡羅拉" },
            new[]{ "Camry", "凯美瑞", "Camry", "Camry", "Camry", "Камри", "カムリ", "Camry", "凱美瑞" },
            new[]{ "Civic", "思域", "Civic", "Civic", "Civic", "Сивик", "シビック", "Civic", "思域" },
            new[]{ "Accord", "雅阁", "Accord", "Accord", "Accord", "Акорд", "アコード", "Accord", "雅閣" },
            new[]{ "Tacoma", "塔科马", "Tacoma", "Tacoma", "Tacoma", "Такома", "タコマ", "Tacoma", "塔科馬" },
            new[]{ "Land Cruiser", "兰德酷路泽", "Land Cruiser", "Land Cruiser", "Land Cruiser", "Ленд Крузер", "ランドクルーザー", "Land Cruiser", "蘭德酷路澤" },
            new[]{ "Wrangler", "牧马人", "Wrangler", "Wrangler", "Wrangler", "Вранглер", "ラングラー", "Wrangler", "牧馬人" },
            new[]{ "Cherokee", "切诺基", "Cherokee", "Cherokee", "Cherokee", "Чероки", "チェロキー", "Cherokee", "切諾基" },
            new[]{ "Grand Cherokee", "大切诺基", "Grand Cherokee", "Grand Cherokee", "Grand Cherokee", "Гранд Чероки", "グランドチェロキー", "Grand Cherokee", "大切諾基" },
            new[]{ "Rubicon", "卢比肯", "Rubicon", "Rubicon", "Rubicon", "Рубикон", "ルビコン", "Rubicon", "盧比肯" },
            new[]{ "Sahara", "撒哈拉", "Sahara", "Sahara", "Sahara", "Сахара", "サハラ", "Sahara", "撒哈拉" },
            new[]{ "Challenger", "挑战者", "Challenger", "Challenger", "Challenger", "Челленджер", "チャレンジャー", "Challenger", "挑戰者" },
            new[]{ "Charger", "战马", "Charger", "Charger", "Charger", "Чарджер", "チャージャー", "Charger", "戰馬" },
            new[]{ "Durango", "杜兰戈", "Durango", "Durango", "Durango", "Дуранго", "デュランゴ", "Durango", "杜蘭戈" },
            new[]{ "Cybertruck", "赛博越野车", "Cybertruck", "Cybertruck", "Cybertruck", "Кибертрак", "サイバートラック", "Cybertruck", "賽博越野車" },
            new[]{ "Mustang", "野马", "Mustang", "Mustang", "Mustang", "Мустанг", "マスタング", "Mustang", "野馬" },
            new[]{ "LEAF", "聆风", "LEAF", "LEAF", "LEAF", "Лиф", "リーフ", "LEAF", "聆風" },
            new[]{ "ARIYA", "艾睿雅", "ARIYA", "ARIYA", "ARIYA", "Ария", "アリヤ", "ARIYA", "艾睿雅" },
            new[]{ "Evoque", "极光", "Evoque", "Evoque", "Evoque", "Эвок", "エヴォーク", "Evoque", "極光" },
            new[]{ "Range Rover", "路虎揽胜", "Range Rover", "Range Rover", "Range Rover", "Рейндж Ровер", "レンジローバー", "Range Rover", "路虎攬勝" },
            new[]{ "Land Rover", "路虎", "Land Rover", "Land Rover", "Land Rover", "Ленд Ровер", "ランドローバー", "Land Rover", "路虎" },
            new[]{ "Defender", "卫士", "Defender", "Defender", "Defender", "Дефендер", "ディフェンダー", "Defender", "衛士" },
            new[]{ "Carrera", "卡雷拉", "Carrera", "Carrera", "Carrera", "Каррера", "カレラ", "Carrera", "卡雷拉" },
            new[]{ "Bearcat", "熊熊装甲车", "Bearcat", "Bearcat", "Bearcat", "Bearcat", "ベアキャット", "Bearcat", "熊熊裝甲車" },
            new[]{ "Bear Cat", "熊熊装甲车", "Bear Cat", "Bear Cat", "Bear Cat", "Bearcat", "ベアキャット", "Bear Cat", "熊熊裝甲車" },
            new[]{ "Velocity", "velocity", "Velocity", "Velocity", "Velocity", "Velocity", "ベロシティ", "Velocity", "velocity" },
            new[]{ "C8000", "C8000", "C8000", "C8000", "C8000", "C8000", "C8000", "C8000", "C8000" },
        };

        // ONE regex matching every keyword, longest phrases first so
        // "Fire Truck" wins over "Fire"/"Truck". A single MatchEvaluator pass
        // guarantees each source word is replaced exactly ONCE — sequential
        // per-word Replace() would re-translate English words that appear
        // inside another language's translation (e.g. "Bus"/"Taxi").
        private static Regex _pattern;
        private static System.Collections.Generic.Dictionary<string, int> _byWord;

        private static void EnsureBuilt()
        {
            if (_pattern != null) return;
            int n = Words.Length;
            int[] order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            // insertion sort by English key length, descending
            for (int i = 1; i < n; i++)
            {
                int cur = order[i];
                int j = i - 1;
                while (j >= 0 && Words[order[j]][0].Length < Words[cur][0].Length)
                {
                    order[j + 1] = order[j];
                    j--;
                }
                order[j + 1] = cur;
            }
            string[] alts = new string[n];
            _byWord = new System.Collections.Generic.Dictionary<string, int>(
                StringComparer.OrdinalIgnoreCase);
            for (int k = 0; k < n; k++)
            {
                int idx = order[k];
                alts[k] = Regex.Escape(Words[idx][0]);
                if (!_byWord.ContainsKey(Words[idx][0])) _byWord.Add(Words[idx][0], idx);
            }
            _pattern = new Regex(@"\b(?:" + string.Join("|", alts) + @")\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        private static int CodeIndex(string code)
        {
            for (int i = 0; i < Codes.Length; i++)
                if (Codes[i] == code) return i;
            return 0; // unknown -> keep English
        }

        /// <summary>Best-effort localisation of a workshop vehicle name.</summary>
        public static string Localize(string name)
        {
            if (string.IsNullOrEmpty(name)) return name ?? string.Empty;
            string code = L.Code;
            if (code == "en") return name;       // already English
            int col = CodeIndex(code);
            if (col <= 0) return name;

            EnsureBuilt();
            return _pattern.Replace(name, delegate(Match m)
            {
                int idx;
                if (!_byWord.TryGetValue(m.Value, out idx)) return m.Value;
                string replacement = Words[idx][col];
                return string.IsNullOrEmpty(replacement) ? m.Value : replacement;
            });
        }
    }
}
