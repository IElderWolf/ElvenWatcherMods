using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // The mods are written in Russian; with English chosen every piece of text is looked up in the table below. What is not in the
    // table stays as it is. The language is changed at once, in the F8 menu.
    internal static class Lang
    {
        internal static ConfigEntry<string> Chosen;
        internal const string Ru = "Русский", En = "English";
        internal static readonly string[] All = { Ru, En };
        private static bool _english;

        internal static bool English { get { return _english; } set { Chosen.Value = value ? En : Ru; } }

        // Before all other settings: their descriptions are written to the file in the chosen language.
        internal static void Bind(ConfigFile config)
        {
            Chosen = config.Bind("Interface", "Language", En, new ConfigDescription("Язык модов / Language of the mods.", new AcceptableValueList<string>(Ru, En)));
            _english = Chosen.Value == En;
            Chosen.SettingChanged += (o, e) => _english = Chosen.Value == En;
        }

        internal static string T(string text)
        {
            string found;
            return _english && text != null && Table.TryGetValue(text, out found) ? found : text;
        }

        private static readonly Dictionary<string[], string[]> Lists = new Dictionary<string[], string[]>();

        internal static string[] T(string[] texts)
        {
            if (!_english) { return texts; }
            string[] ready;
            if (!Lists.TryGetValue(texts, out ready)) { Lists[texts] = ready = Array.ConvertAll(texts, T); }
            return ready;
        }

        // Names of outfits and hair colours are also names of files and settings, so they are translated only where they are shown.
        internal static string Name(string text)
        {
            string found;
            if (!_english || text == null) { return text; }
            if (Looks.TryGetValue(text, out found) || Table.TryGetValue(text, out found)) { return found; }
            return text;
        }

        private const string Wears = "Наряд: ", Hair = ", волосы ", Page = "Наряды   ", Dot = "    ·    ", Saved = "Спрайты героини сохранены: ";

        // A whole line of a neighbour mod.
        internal static string Line(string text)
        {
            if (!_english || string.IsNullOrEmpty(text)) { return text; }
            string known = Name(text);
            if (!ReferenceEquals(known, text)) { return known; }
            if (text.StartsWith(Saved, StringComparison.Ordinal)) { return "Heroine sprites saved: " + text.Substring(Saved.Length); }
            int dot = text.IndexOf(Dot, StringComparison.Ordinal);
            if (text.StartsWith(Page, StringComparison.Ordinal) && dot > 0) { return "Outfits   " + text.Substring(Page.Length, dot - Page.Length) + Dot + Name(text.Substring(dot + Dot.Length)); }
            bool wears = text.StartsWith(Wears, StringComparison.Ordinal);
            string look = wears ? text.Substring(Wears.Length) : text;
            int hair = look.IndexOf(Hair, StringComparison.Ordinal);
            if (!wears && hair < 0) { return text; }
            string outfit = hair < 0 ? look : look.Substring(0, hair);
            return (wears ? "Outfit: " : "") + Name(outfit) + (hair < 0 ? "" : ", hair: " + Small(look.Substring(hair + Hair.Length)));
        }

        private static string Small(string hair)
        {
            if (hair.Length == 0) { return hair; }
            string full = char.ToUpperInvariant(hair[0]) + hair.Substring(1), found;
            return Looks.TryGetValue(full, out found) ? found.ToLowerInvariant() : hair;
        }

        // --- neighbour mods: their files stay as they are, the text is replaced on its way to the screen ---

        private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        internal static void Neighbours()
        {
            var harmony = new Harmony("user.elvenwatcher.tweaks.lang");
            foreach (string id in new[] { "user.elvenwatcher.heroineoutfits", "user.elvenwatcher.swordmouseaim" })
            {
                Assembly mod = Loaded(id);
                Type link = mod == null ? null : mod.GetType("ElvenWatcherMods.LookLink");
                MethodInfo message = link == null ? null : link.GetMethod("Message", Any, null, new[] { typeof(string), typeof(float) }, null);
                Patch(harmony, message, "BeforeMessage", null);
            }
            Assembly pages = Loaded("user.elvenwatcher.wardrobepages");
            Type wardrobe = pages == null ? null : pages.GetType("WardrobePages");
            if (wardrobe == null) { return; }
            Patch(harmony, wardrobe.GetMethod("Wrap", Any, null, new[] { typeof(string) }, null), "BeforeWrap", null);
            Patch(harmony, wardrobe.GetMethod("Draw", Any), null, "Labels");
        }

        private static Assembly Loaded(string id)
        {
            BepInEx.PluginInfo info;
            return BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(id, out info) && info.Instance != null ? info.Instance.GetType().Assembly : null;
        }

        private static void Patch(Harmony harmony, MethodInfo target, string prefix, string transpiler)
        {
            if (target == null) { return; }
            try
            {
                harmony.Patch(target, prefix == null ? null : new HarmonyMethod(typeof(Lang).GetMethod(prefix, Any)), null, transpiler == null ? null : new HarmonyMethod(typeof(Lang).GetMethod(transpiler, Any)));
            }
            catch (Exception e) { Plugin.Log.LogWarning("Не переводится " + target.DeclaringType + "." + target.Name + ": " + e.Message); }
        }

        private static void BeforeMessage(ref string __0) { __0 = Line(__0); }

        private static void BeforeWrap(ref string __0) { __0 = Name(__0); }

        private static IEnumerable<CodeInstruction> Labels(IEnumerable<CodeInstruction> code)
        {
            MethodInfo label = typeof(GUI).GetMethod("Label", new[] { typeof(Rect), typeof(string), typeof(GUIStyle) }), button = typeof(GUI).GetMethod("Button", new[] { typeof(Rect), typeof(string) });
            foreach (CodeInstruction c in code)
            {
                if (c.opcode == OpCodes.Call && Equals(c.operand, label)) { c.operand = typeof(Lang).GetMethod("Label", Any); }
                else if (c.opcode == OpCodes.Call && Equals(c.operand, button)) { c.operand = typeof(Lang).GetMethod("Button", Any); }
                yield return c;
            }
        }

        private static void Label(Rect place, string text, GUIStyle style) { GUI.Label(place, Line(text), style); }

        private static bool Button(Rect place, string text) { return GUI.Button(place, Line(text)); }

        private static readonly Dictionary<string, string> Looks = new Dictionary<string, string>
        {
            { "Обычный", "Default" },
            { "Аметист", "Amethyst" },
            { "Багровая", "Crimson" },
            { "Бездонная сирена", "Abyssal Siren" },
            { "Боевая", "Battle" },
            { "Вампир", "Vampire" },
            { "Гранатовая корона", "Garnet Crown" },
            { "Грозовой опал", "Storm Opal" },
            { "Звёздная бездна", "Starry Abyss" },
            { "Золотая", "Golden" },
            { "Императрица", "Empress" },
            { "Кровавая роза", "Blood Rose" },
            { "Ледяная", "Ice" },
            { "Лунный фарфор", "Lunar Porcelain" },
            { "Медный рассвет", "Copper Dawn" },
            { "Нефритовая стража", "Jade Guard" },
            { "Паладин", "Paladin" },
            { "Пламя", "Flame" },
            { "Полуночный прилив", "Midnight Tide" },
            { "Призрачный лотос", "Ghost Lotus" },
            { "Сакура", "Sakura" },
            { "Сапфир", "Sapphire" },
            { "Солнечный феникс", "Solar Phoenix" },
            { "Тень", "Shadow" },
            { "Чёрная", "Black" },
            { "Обычные", "Default" },
            { "Чёрные", "Black" },
            { "Каштановые", "Chestnut" },
            { "Рыжие", "Ginger" },
            { "Алые", "Scarlet" },
            { "Серебряные", "Silver" },
            { "Розовые", "Pink" },
            { "Синие", "Blue" },
            { "Фиолетовые", "Purple" },
            { "Бирюзовые", "Turquoise" },
            { "Зелёные", "Green" },
            { "Северное сияние", "Northern Lights" },
            { "Опаловый закат", "Opal Sunset" },
            { "Аметистовый лёд", "Amethyst Ice" },
            { "Павлиньи", "Peacock" },
            { "Чёрная вишня", "Black Cherry" },
            { "Цвет волос", "Hair colour" },
            { "Случайный образ", "Random look" },
            { "Далее", "Next" },
            { "Нарядов пока нет", "No outfits yet" },
            { "Меч бьёт в сторону мыши", "Sword strikes toward the mouse" },
            { "Меч бьёт в сторону движения", "Sword strikes where you move" },
        };

        private static readonly Dictionary<string, string> Table = new Dictionary<string, string>
        {
            { "Усиленные навыки лучника. Вступает в силу после перезапуска игры.", "Stronger archer skills. Takes effect after restarting the game." },
            { "Моды на наряды ищут, что переодеть, только когда появилось что-то новое, а не несколько раз в секунду.", "Outfit mods look for something to dress only when something new appears, not several times a second." },
            { "Бесплатный сброс характеристик (без AP) и талантов (без золота), без дневного лимита, на любой сложности.", "Free reset of attributes (no AP) and talents (no gold), without the daily limit, on any difficulty." },
            { "Останавливать таймер экспедиции.", "Stop the expedition timer." },
            { "Включить множитель опыта.", "Turn on the experience multiplier." },
            { "Множитель опыта: 2 = 200%.", "Experience multiplier: 2 = 200%." },
            { "Использовать свой лимит партнёров вместо лимита фермы.", "Use your own partner limit instead of the farm's." },
            { "Сколько партнёров можно держать (в игре 10-50, зависит от уровня фермы).", "How many partners you can keep (10-50 in the game, depending on the farm level)." },
            { "На сколько процентов снизить ежедневное содержание партнёров: 0 = как в игре, 100 = бесплатно.", "By how many percent to lower the daily partner upkeep: 0 = as in the game, 100 = free." },
            { "Помечать правильные ответы в викторине Королевы.", "Mark the right answers in the Queen's quiz." },
            { "Включить множитель золота за убитых врагов.", "Turn on the multiplier of gold for killed enemies." },
            { "Множитель золота за убитых врагов: 2 = вдвое больше.", "Multiplier of gold for killed enemies: 2 = twice as much." },
            { "Включить множитель подбираемых ресурсов.", "Turn on the multiplier of picked up resources." },
            { "Множитель подбираемых ресурсов: 2 = вдвое больше.", "Multiplier of picked up resources: 2 = twice as much." },
            { "Сколько AP выставлять.", "How much AP to set." },
            { "Открыть или закрыть меню мода.", "Open or close the mod menu." },
            { "Выставить AP равным значению AP.Value.", "Set AP to the value of AP.Value." },
            { "Включить или выключить остановку таймера.", "Turn the timer stop on or off." },
            { "Открыть или закрыть редактор партнёров.", "Open or close the partner editor." },
            { "Компаньоны: пассивный режим или бой.", "Companions: passive mode or fighting." },
            { "Во сколько раз дальше от героини компаньоны могут уходить в бою. 1 = как в игре.", "How many times farther from the heroine companions may go in a fight. 1 = as in the game." },
            { "[моды на наряды]", "[outfit mods]" },
            { "Таймер экспедиции остановлен", "Expedition timer stopped" },
            { "Таймер экспедиции идёт", "Expedition timer running" },
            { "Компаньоны: пассивный режим", "Companions: passive mode" },
            { "Компаньоны: в бой", "Companions: fight" },
            { "Сначала загрузите сохранение", "Load a save first" },
            { "Компаньоны не сражаются [", "Companions are not fighting [" },
            { "Наряды героини", "Heroine outfits" },
            { "Дополнительные навыки", "Extra skills" },
            { "Мастерство ковки", "Forging mastery" },
            { "Редактор партнёров", "Partner editor" },
            { " Бесплатный респек (характеристики и таланты)", " Free respec (attributes and talents)" },
            { " Остановить таймер экспедиции [", " Stop the expedition timer [" },
            { "Монстры в экспедиции: x", "Monsters on expeditions: x" },
            { " (как в игре)", " (as in the game)" },
            { " Множитель опыта: ", " Experience multiplier: " },
            { " Золото с врагов: x", " Gold from enemies: x" },
            { " Подбираемые ресурсы: x", " Picked up resources: x" },
            { "Шанс статуэток: x", "Statuette chance: x" },
            { ", с обычного врага около ", ", common enemies about " },
            { " Обработка материалов: мастерство до 30 уровня", " Material processing: mastery up to level 30" },
            { "AP сейчас: ", "Current AP: " },
            { "нет данных", "no data" },
            { "Задать AP [", "Set AP [" },
            { "Введите число от 0 до ", "Enter a number from 0 to " },
            { "Наряды героини: ", "Heroine outfits: " },
            { "Навыки на кнопки 1-5 ставятся на странице навыков игры", "Skills are put on keys 1-5 on the game's own skill page" },
            { " Полоска 1-5 на карте поменьше", " Smaller 1-5 bar on the map" },
            { "Доп. навыки на кнопках 1-5", "Extra skills on keys 1-5" },
            { " Новые навыки всех классов", " New skills for all classes" },
            { " (нужен перезапуск)", " (restart needed)" },
            { " Усиленные навыки лучника", " Stronger archer skills" },
            { " Пассивный таунт воина", " Passive warrior taunt" },
            { " Spirit Step+: 10 сек невидимость и усиление", " Spirit Step+: 10 sec of invisibility and bonus" },
            { " Revenge Arrow: действует 30 сек", " Revenge Arrow: lasts 30 sec" },
            { "Дальность стрел: x", "Arrow range: x" },
            { "Дальность меча: +", "Sword range: +" },
            { "Дальность и время навыков изменятся после перезапуска", "Range and skill durations will change after a restart" },
            { " Компаньоны не сражаются [", " Companions do not fight [" },
            { "Компаньоны отходят в бою: x", "Companions may go farther in a fight: x" },
            { "Перезарядка приручения: ", "Taming cooldown: " },
            { "нет", "none" },
            { " сек", " sec" },
            { " Свой лимит партнёров: ", " Own partner limit: " },
            { "Задать лимит партнёров", "Set partner limit" },
            { "Лимит партнёров: ", "Partner limit: " },
            { "Введите число от 1 до 500", "Enter a number from 1 to 500" },
            { "Содержание партнёров: -", "Partner upkeep: -" },
            { "Редактор партнёров [", "Partner editor [" },
            { " Помечать верные ответы в викторине", " Mark the right answers in the quiz" },
            { " Трекер мастерства ковки в мастерской", " Forging mastery tracker in the workshop" },
            { " Недостающие статуэтки на выборе экспедиции", " Missing statuettes when choosing an expedition" },
            { " Лапки пойманных на карте экспедиций", " Paw marks of caught monsters on the expedition map" },
            { " Список статуэток во время экспедиции", " Statuette list during an expedition" },
            { " В списке: лапка - кто пойман, кто нет", " In the list: a paw shows who is caught and who is not" },
            { " Оформление окон в стиле игры", " Game-style windows" },
            { " Сообщать об обновлениях модов в главном меню", " Tell about mod updates in the main menu" },
            { "Проверить обновления (сейчас ", "Check for updates (now " },
            { "Замерить нагрузку (30 секунд)", "Measure performance (30 seconds)" },
            { "Закрыть [", "Close [" },
            { "Полоска навыков 1-5 на треть меньше обычной.", "The 1-5 skill bar is a third smaller than the usual one." },
            { "Дополнительные навыки на кнопках 1-5.", "Extra skills on keys 1-5." },
            { "Кнопка дополнительного навыка ", "Key of extra skill " },
            { "Навыки на дополнительных кнопках, через |.", "Skills on the extra keys, separated by |." },
            { "Положение панели навыков по горизонтали, %.", "Horizontal position of the skill bar, %." },
            { "Положение панели навыков по вертикали, %.", "Vertical position of the skill bar, %." },
            { "Сначала загрузите сохранение.", "Load a save first." },
            { " Включить дополнительные кнопки", " Turn on the extra keys" },
            { "1. Выберите кнопку:", "1. Choose a key:" },
            { "2. Выберите навык:", "2. Choose a skill:" },
            { "У этого оружия пока нет изученных навыков.", "This weapon has no learned skills yet." },
            { " (уже на ", " (already on " },
            { "Очистить кнопку ", "Clear key " },
            { "Положение панели навыков на экране:", "Position of the skill bar on the screen:" },
            { " Полоска 1-5 поменьше", " Smaller 1-5 bar" },
            { "Сейчас вы на карте: изменения заработают со следующего выхода.", "You are on the map now: changes will work from the next trip." },
            { "Изменения заработают при следующем выходе на карту.", "Changes will work the next time you enter a map." },
            { "ПКМ", "RMB" },
            { "Показывать трекер мастерства на странице создания снаряжения.", "Show the mastery tracker on the equipment crafting page." },
            { "Трекер свёрнут.", "The tracker is folded." },
            { "Положение окна, меньше 0 = у правого края.", "Window position, below 0 = at the right edge." },
            { "Положение окна.", "Window position." },
            { "Всего по всем видам: ", "All kinds together: " },
            { "Положите материалы, чтобы увидеть шанс улучшить запись. Наведите мышь на предмет для подробностей.", "Put in materials to see the chance of a better record. Point at an item for details." },
            { "Ступень ", "Tier " },
            { "ещё не было", "not made yet" },
            { "\nДоход: ", "\nIncome: " },
            { " в день", " per day" },
            { ", дальше ", ", next " },
            { "\nУже максимум, ковать для записи незачем", "\nAlready at the maximum, no need to forge more for the record" },
            { "\nШанс улучшить запись: ", "\nChance of a better record: " },
            { "Оформление окон мода в стиле игры.", "Mod windows in the style of the game." },
            { "Замер начнётся через 3 секунды. Играйте как обычно.", "Measuring starts in 3 seconds. Play as usual." },
            { "Замер готов, он записан в лог.", "Measuring is done, the result is in the log." },
            { "Замер не получился, подробности в логе.", "Measuring failed, see the log for details." },
            { "главный цикл игры не найден", "the game's main loop was not found" },
            { "[интерфейс: пересборка]", "[interface: rebuild]" },
            { "[рисунок Spine: создание]", "[Spine drawing: creation]" },
            { "[рисунки Spine: кадр]", "[Spine drawings: frame]" },
            { " с: ", " s: " },
            { " мс; системы ", " ms; systems " },
            { ", прочее ", ", other " },
            { ", вне кадра ", ", outside the frame " },
            { ", уборка памяти", ", memory cleanup" },
            { "=== Замер нагрузки, ", "=== Performance measurement, " },
            { ", предел ", ", limit " },
            { " | монстры x", " | monsters x" },
            { "Кадров ", "Frames " },
            { "; кадр в среднем ", "; average frame " },
            { " мс, 99% быстрее ", " ms, 99% are faster than " },
            { ", худший ", ", worst " },
            { "; дольше 33 мс: ", "; longer than 33 ms: " },
            { ", дольше 50 мс: ", ", longer than 50 ms: " },
            { "Из кадра: системы игры ", "Within a frame: game systems " },
            { ", прочее до конца кадра (анимация, интерфейс, отрисовка) ", ", the rest of the frame (animation, interface, drawing) " },
            { ", ожидание видеокарты и экрана ", ", waiting for the graphics card and screen " },
            { " мс; окно и обновление этого мода ", " ms; window and update of this mod " },
            { "В бою в среднем: существ ", "In a fight on average: creatures " },
            { ", снарядов ", ", projectiles " },
            { "; мусор ", "; garbage " },
            { " МБ/с, уборок памяти ", " MB/s, memory cleanups " },
            { ", кадр с уборкой ", ", frame with a cleanup " },
            { " мс", " ms" },
            { "Самые дорогие (мс на кадр | худший раз | мусор КБ на кадр):", "Most expensive (ms per frame | worst single | garbage KB per frame):" },
            { "Больше всего мусора (КБ на кадр):", "Most garbage (KB per frame):" },
            { "Самые долгие разовые (мс):", "Longest single ones (ms):" },
            { "Кадры дольше ", "Frames longer than " },
            { " мс:", " ms:" },
            { " не было", " none" },
            { "Новые навыки воина и лучника. Вступает в силу после перезапуска игры.", "New skills for all classes. Takes effect after restarting the game." },
            { "на себя", "self" },
            { "на город", "town" },
            { "на вылазку", "expedition" },
            { "на игрока", "player" },
            { "на игрока и свой вид в отряде", "player and own kind in the party" },
            { "на свой вид в отряде", "own kind in the party" },
            { "на игрока и весь отряд", "player and the whole party" },
            { ", всегда", ", always" },
            { ", при отправке на территорию", ", when sent to a territory" },
            { "Выберите партнёра слева.", "Choose a partner on the left." },
            { "Закрыть редактор", "Close the editor" },
            { "Партнёров: ", "Partners: " },
            { ". Сортировка:", ". Sort by:" },
            { "Уровень", "Level" },
            { "Звёзды", "Stars" },
            { "Имя", "Name" },
            { "*  ур. ", "*  lv. " },
            { " (выше)", " (above)" },
            { " (ниже)", " (below)" },
            { "Переименовать", "Rename" },
            { "Потенциал: ", "Potential: " },
            { "Верность", "Loyalty" },
            { "Цена приручения", "Taming cost" },
            { "Мин.", "Min" },
            { "Сейчас: HP ", "Now: HP " },
            { ", атака ", ", attack " },
            { ", защита ", ", defense " },
            { ", крит ", ", crit " },
            { "%, место в отряде ", "%, party cost " },
            { "Особенности (", "Traits (" },
            { "). Работают, только если звёзд у партнёра не меньше, чем у особенности.", "). A trait works only if the partner has at least as many stars as the trait." },
            { "Добавить особенность", "Add a trait" },
            { "Случайный набор", "Random set" },
            { "Применить", "Apply" },
            { "Сбросить правки", "Discard edits" },
            { "Вернуть как было", "Restore as it was" },
            { "Во время боя и экспедиции менять партнёров нельзя.", "Partners cannot be changed during a fight or an expedition." },
            { "Есть непримененные правки.", "There are edits not applied yet." },
            { "Выберите особенность, звёзды:", "Choose a trait, stars:" },
            { "Назад", "Back" },
            { "Особенностей этого уровня: ", "Traits of this level: " },
            { " из ", " of " },
            { ". Показаны только те, что игра могла бы дать этому партнёру. В скобках - на кого действует; «всегда» - достаточно владеть партнёром, остальное - пока он в отряде.", ". Only those the game could give this partner are shown. In brackets: who it affects; \"always\" means owning the partner is enough, the rest work while it is in the party." },
            { "Изменения применены: ", "Changes applied: " },
            { "Ошибка, партнёр не изменён", "Error, the partner was not changed" },
            { "Возвращено как было: ", "Restored as it was: " },
            { "Окно переименования недоступно", "The rename window is not available" },
            { "Таунт воина работает всегда, без кнопки. Вступает в силу после перезапуска игры.", "The warrior's taunt always works, without a key. Takes effect after restarting the game." },
            { "Очки навыков: во сколько раз больше, чем в игре (2 за уровень), в том числе за уже полученные уровни. Меняйте в меню F8: при уменьшении лишние очки отзываются.", "Skill points: how many times more than in the game (2 per level), including levels already gained. Change it in the F8 menu: when lowered, the extra points are taken back." },
            { "Очки талантов: во сколько раз больше, чем в игре, в том числе за уже полученные. Меняйте в меню F8: при уменьшении лишние очки отзываются.", "Talent points: how many times more than in the game, including those already gained. Change it in the F8 menu: when lowered, the extra points are taken back." },
            { "характеристики", "attributes" },
            { "характеристики (кроме Command)", "attributes (except Command)" },
            { "навыки (", "skills (" },
            { "таланты", "talents" },
            { "Очки характеристик: x", "Attribute points: x" },
            { " (как в игре, 4 за уровень)", " (as in the game, 4 per level)" },
            { " за уровень", " per level" },
            { "Очки навыков: x", "Skill points: x" },
            { " (как в игре, 2 за уровень)", " (as in the game, 2 per level)" },
            { "Очки талантов: x", "Talent points: x" },
            { "Очки пересчитаны", "Points recounted" },
            { "Сброшены ", "Reset: " },
            { ", очки свободны", ". The points are free to spend" },
            { "Отмена", "Cancel" },
            { "Во время боя менять нельзя", "Cannot be changed during a fight" },
            { "Таланты ещё не загружены", "Talents are not loaded yet" },
            { "Характеристики: было ", "Attributes: now " },
            { ", станет ", ", will be " },
            { "Навыки на класс: было ", "Skills per class: now " },
            { "Таланты: было ", "Talents: now " },
            { "\nCommand тоже уменьшится: проверьте, помещается ли отряд", "\nCommand will go down too: check that your party still fits" },
            { "\nПотрачено больше, чем останется. Будут сброшены: ", "\nMore is spent than will remain. These will be reset: " },
            { "Множитель очков стал меньше. Сброшены ", "The point multiplier became smaller. Reset: " },
            { "Во сколько раз дальше летят стрелы героини. 1 = как в игре. После перезапуска игры.", "How many times farther the heroine's arrows fly. 1 = as in the game. After restarting the game." },
            { "Во сколько раз дальше достаёт меч героини. 1 = как в игре. После перезапуска игры.", "How many times farther the heroine's sword reaches. 1 = as in the game. After restarting the game." },
            { "Spirit Step+: невидимость и усиление после неё по 10 секунд. После перезапуска игры.", "Spirit Step+: invisibility and the bonus after it last 10 seconds each. After restarting the game." },
            { "Revenge Arrow действует 30 секунд. После перезапуска игры.", "Revenge Arrow lasts 30 seconds. After restarting the game." },
            { "Больше не используется, см. AttributePointMultiplier.", "No longer used, see AttributePointMultiplier." },
            { "Очки характеристик: во сколько раз больше, чем в игре (4 за уровень), в том числе за уже полученные уровни. Меняйте в меню F8: при уменьшении лишние очки отзываются.", "Attribute points: how many times more than in the game (4 per level), including levels already gained. Change it in the F8 menu: when lowered, the extra points are taken back." },
            { "Во сколько раз больше монстров на карте экспедиции. 1 = как в игре.", "How many times more monsters there are on an expedition map. 1 = as in the game." },
            { "Во сколько раз чаще выпадают статуэтки. 1 = как в игре.", "How many times more often statuettes drop. 1 = as in the game." },
            { "Отмечать на выборе места экспедиции существ, чьей статуэтки ещё нет в библиотеке.", "When choosing an expedition place, mark creatures whose statuette is not in the library yet." },
            { "На выборе места экспедиции отмечать лапкой, какие существа уже пойманы, а какие нет.", "When choosing an expedition place, show with a paw which creatures are caught and which are not." },
            { "Список статуэток местных существ во время экспедиции, под кнопкой отступления.", "List of statuettes of local creatures during an expedition, under the retreat button." },
            { "В этом списке отмечать лапкой, какие существа уже пойманы, а какие нет.", "In this list, show with a paw which creatures are caught and which are not." },
            { "На сколько процентов короче перезарядка приручения. 0 = как в игре, 100 = без перезарядки.", "By how many percent the taming cooldown is shorter. 0 = as in the game, 100 = no cooldown." },
            { "При запуске игры спрашивать GitHub, нет ли новой версии модов, и сообщать о ней в главном меню. Сам мод ничего не скачивает и не ставит.", "When the game starts, ask GitHub whether there is a new version of the mods and tell about it in the main menu. The mod itself downloads and installs nothing." },
            { "Проверяю обновления модов…", "Checking for mod updates…" },
            { "Не удалось проверить обновления. Попробуйте позже.", "Could not check for updates. Try again later." },
            { "Скачиваю лаунчер…", "Downloading the launcher…" },
            { "Не удалось скачать лаунчер. Он есть на странице релиза.", "Could not download the launcher. It is on the release page." },
            { "Закрываю игру…", "Closing the game…" },
            { "Вышло обновление модов ", "Mod update available: " },
            { "\nСейчас стоит ", "\nInstalled now: " },
            { "Моды обновлены, версия ", "Mods are up to date, version " },
            { "\nОбновить можно из главного меню", "\nYou can update from the main menu" },
            { "Обновить", "Update" },
            { "Лаунчер", "Launcher" },
            { "Что нового", "What's new" },
            { "Позже", "Later" },
            { "Закрыть", "Close" },
            { "Мастерство обработки материалов растёт до 30 уровня вместо 10.", "Material processing mastery grows to level 30 instead of 10." },
            { "Редактор партнёров: любое число особенностей каждого ранга.", "Partner editor: any number of traits of every rank." },
            { "Сколько особенностей каждого ранга самое меньшее получает пойманный монстр. 0 = как в игре.", "The least number of traits of every rank a caught monster gets. 0 = as in the game." },
            { "Особенности пойманных: как в игре", "Traits of caught monsters: as in the game" },
            { "Особенности пойманных: не меньше ", "Traits of caught monsters: at least " },
            { " на каждый ранг", " of every rank" },
            { " Без лимита: сколько угодно особенностей каждого ранга", " No limit: any number of traits of every rank" },
            { ", без лимита", ", no limit" },
            { " Наряд в сценах и галерее CG", " Outfit in scenes and the CG gallery" },
            { "Добыча", "Loot" },
            { "Героиня", "Heroine" },
            { "Отряд", "Party" },
            { "Экран", "Screen" },
            { "Меч", "Sword" },
            { "Лук", "Bow" },
            { "Посох", "Staff" },
            { "меч", "sword" },
            { "лук", "bow" },
            { "посох", "staff" },
            { "обычное", "common" },
            { "редкое", "rare" },
            { "эпическое", "epic" },
            { "легендарное", "legendary" },
            { "Сила", "Strength" },
            { "Ловкость", "Agility" },
            { "Живучесть", "Vitality" },
            { "Интеллект", "Intelligence" },
            { "Макс.", "Max" },
        };
    }
}
