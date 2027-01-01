// ============================================================
// ParameterDefinitions.cs — ОПИС ПАРАМЕТРІВ.
// Тут лише дані: назви, одиниці, тип поля. Щоб додати/змінити
// параметр, достатньо змінити цей файл — інтерфейс побудується сам.
// ============================================================
namespace LA_Viewer;

// Тип поля введення
public enum FieldKind
{
    Text,   // довільний текст (наприклад, діапазон висоти "3-13")
    Number, // число (приймає цифри, кому/крапку, мінус)
    Combo   // вибір зі списку (якісні параметри)
}

// Опис одного параметра ЛА
public class ParamDef
{
    public string Name { get; }          // Назва в таблиці (без одиниць)
    public string Unit { get; }          // Одиниця виміру (може бути порожня)
    public FieldKind Kind { get; }       // Тип поля
    public string[] Options { get; }     // Варіанти вибору (лише для Combo)

    public ParamDef(string name, string unit, FieldKind kind, params string[] options)
    {
        Name = name; Unit = unit; Kind = kind; Options = options;
    }

    // Текст, що показується біля поля: "Довжина корпусу, м"
    public string Caption => string.IsNullOrEmpty(Unit) ? Name : $"{Name}, {Unit}";
}

public static class ParameterDefinitions
{
    // Вкладка 1: Характеристики ЛА (перші 7 параметрів таблиці)
    public static readonly ParamDef[] General =
    {
        new("Клас ЛА", "", FieldKind.Combo, "Повітря-Повітря", "Повітря-Поверхня", "Поверхня-Повітря"),
        new("Аеродинамічна схема", "", FieldKind.Combo, "Качка", "Нормальна", "Поворотне крило"),
        new("Схема розташування крил", "", FieldKind.Combo, "+-+", "X-X"),
        new("Схема розташування керуючих поверхонь", "", FieldKind.Combo, "+-+", "X-X"),
        new("Максимальна дальність D", "км", FieldKind.Number),
        new("Максимальна швидкість", "M", FieldKind.Number),
        new("Діапазон висоти", "км", FieldKind.Text),
    };

    // Вкладка 2: Геометричні характеристики
    public static readonly ParamDef[] Geometry =
    {
        new("Довжина корпусу ЛА", "м", FieldKind.Number),
        new("Довжина носової частини", "м", FieldKind.Number),
        new("Діаметр корпусу", "м", FieldKind.Number),
        new("Розмах крила", "м", FieldKind.Number),
        new("Подовження корпусу", "", FieldKind.Number),          // розраховується
        new("Подовження носової частини", "", FieldKind.Number),  // розраховується
        new("Площа крила", "м²", FieldKind.Number),
        new("Площа двох консолей", "м²", FieldKind.Number),
        new("Відношення площі двох консолей крила до площі крила", "", FieldKind.Number),
        new("Подовження двох консолей крила", "", FieldKind.Number),
        new("Подовження крила", "", FieldKind.Number),
        new("Звуження консолі крила", "", FieldKind.Number),
        new("Звуження крила", "", FieldKind.Number),
        new("Кут стріловидності по передній кромці", "град.", FieldKind.Number),
        new("Кут стріловидності по задній кромці", "град.", FieldKind.Number),
        new("Площа консолі керуючої поверхні", "м²", FieldKind.Number),
        new("Площа двох консолей керуючих поверхонь", "м²", FieldKind.Number),
        new("Подовження керуючої поверхні", "", FieldKind.Number),
        new("Звуження керуючої поверхні", "", FieldKind.Number),
        new("Кут стріловидності керуючої поверхні по передній кромці", "град.", FieldKind.Number),
        new("Кут стріловидності керуючої поверхні по задній кромці", "град.", FieldKind.Number),
        new("Відношення діаметру корпусу до розмаху крила", "", FieldKind.Number), // розраховується
        new("Відношення площі міделевого розрізу корпусу до площі крила", "", FieldKind.Number),
        new("Подовження двигуна", "", FieldKind.Number),
        // Параметри, потрібні для малювання схеми (вкладка "Схема")
        new("Довжина кінцевої хорди крила", "м", FieldKind.Number),
        new("Довжина кінцевої хорди керуючої поверхні", "м", FieldKind.Number),
        new("Довжина хорди крила у точці кріплення до корпусу", "м", FieldKind.Number),
        new("Довжина хорди керуючої поверхні у точці кріплення до корпусу", "м", FieldKind.Number),
        new("Координата X крила", "м", FieldKind.Number),
        new("Координата X керуючої поверхні", "м", FieldKind.Number),
    };

    // Вкладка 3: Масові характеристики
    public static readonly ParamDef[] Mass =
    {
        new("Стартова маса", "кг", FieldKind.Number),
        new("Маса корисного навантаження", "кг", FieldKind.Number),
        new("Щільність компоновки", "кг/м³", FieldKind.Number),
        new("Навантаження на крило", "кг/м²", FieldKind.Number),
    };

    // Правила автоматичного розрахунку: результат = чисельник / знаменник.
    // Кортеж: (що рахуємо, чисельник, знаменник)
    public static readonly (string Target, string Numerator, string Denominator)[] Formulas =
    {
        ("Подовження корпусу",                          "Довжина корпусу ЛА",      "Діаметр корпусу"),
        ("Подовження носової частини",                  "Довжина носової частини", "Діаметр корпусу"),
        ("Відношення діаметру корпусу до розмаху крила","Діаметр корпусу",         "Розмах крила"),
    };
}
