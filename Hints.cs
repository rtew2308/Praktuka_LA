namespace LA_App;

// Підказки для введення даних каталогу.
public static class Hints
{
    private static readonly Dictionary<string, string> Descriptions = new()
    {
        ["Клас ЛА"] = "Категорія малого цивільного літального апарата.",
        ["Виробник"] = "Назва виробника або автора моделі.",
        ["Модель"] = "Назва моделі за документацією виробника.",
        ["Рік випуску"] = "Календарний рік виробництва.",
        ["Матеріал корпусу"] = "Основний матеріал, зазначений виробником.",
        ["Маса у транспортному стані"] = "Маса для зберігання та перевезення за документацією.",
    };

    public static string Description(ParamDef def)
    {
        if (Descriptions.TryGetValue(def.Name, out var description)) return description;
        return def.Kind switch
        {
            FieldKind.Combo => "Виберіть один із варіантів списку.",
            FieldKind.Number => string.IsNullOrEmpty(def.Unit)
                ? "Введіть числове значення."
                : $"Введіть значення у зазначених одиницях: {def.Unit}.",
            _ => "Введіть текстове значення за документацією."
        };
    }
}
