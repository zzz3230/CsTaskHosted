using System.Text.Json.Serialization;

namespace CsTask.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<Subject>))]
public enum Subject
{
    Calculus,           // Матанализ
    LinearAlgebra,      // Линейная алгебра
    DiscreteMath,       // Дискретная математика
    Programming,        // Программирование
    Physics,            // Физика
    English             // Английский язык
}
