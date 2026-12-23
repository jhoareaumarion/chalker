using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Chalker.Domain;

namespace Chalker.Comparison;

/// <summary>
/// How a case is written. Names in camelCase, enums by name; and, so that the app loses nothing:
/// <list type="bullet">
/// <item>a decimal is {"decimal":"102.5"}, because a JSON number would become a double;</item>
/// <item>a part of a session has a "type", as in the database;</item>
/// <item>an id is a text. The random ones are numbered by order of appearance in the case ("id-1"), and one that
/// the rule made is {"newId":true}: the app makes its own. Those of <see cref="MadeUp.Id"/> are written as they are;</item>
/// <item>a unit and its value, a tuple in C#, are {"unit":"cal","value":...}. Any other tuple is refused.</item>
/// </list>
/// Left out: AthleteId, which the app does not have; the id that a part, a line, a set or a quantity has of what holds
/// it, and the movement loaded beside its id, which a rule of the app looks up (<see cref="Implied"/>); and what a class
/// of the domain works out from the rest: a rule that is such a property (Gain, HasScore) is compared by giving its value
/// by name.
/// </summary>
internal sealed class Ids
{
    private readonly Dictionary<Guid, string> _random = [];

    public Ids()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(Shape);
        Options = new(JsonSerializerDefaults.Web)
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            NumberHandling = JsonNumberHandling.Strict,
            TypeInfoResolver = resolver,
            Converters = { new DecimalConverter(), new InstantConverter(), new IdConverter(this), new CountConverter(), new JsonStringEnumConverter<PartType>(JsonNamingPolicy.SnakeCaseLower), new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };
    }

    public JsonSerializerOptions Options { get; }

    /// <summary>From then on, an id not seen yet was made by the rule.</summary>
    public bool InputIsWritten { get; set; }

    /// <summary>The text of an id; null for one that the rule made.</summary>
    private string? Text(Guid id)
    {
        if (MadeUp.IsNamed(id))
        {
            return id.ToString();
        }

        if (!_random.TryGetValue(id, out var text) && !InputIsWritten)
        {
            _random[id] = text = $"id-{_random.Count + 1}";
        }

        return text;
    }

    private static void Shape(JsonTypeInfo info)
    {
        // A list, a number, or a type that has a converter.
        if (info.Kind != JsonTypeInfoKind.Object)
        {
            return;
        }

        if (typeof(ITuple).IsAssignableFrom(info.Type))
        {
            throw new NotSupportedException($"A case holds {info.Type}: its names would be lost. Give an anonymous object.");
        }

        if (info.Type == typeof(SessionPart))
        {
            info.PolymorphismOptions = new() { TypeDiscriminatorPropertyName = "type" };
            foreach (var (type, name) in PartTypes)
            {
                info.PolymorphismOptions.DerivedTypes.Add(new(type, name));
            }
        }

        if (info.Type.Assembly == typeof(Session).Assembly)
        {
            foreach (var property in info.Properties.ToList())
            {
                // A private setter is only seen from the class that declares it.
                var member = (PropertyInfo)property.AttributeProvider!;
                if (Implied.Contains((member.DeclaringType!, member.Name)) || member.Name == nameof(Session.AthleteId)
                    || member.DeclaringType!.GetProperty(member.Name) is { CanWrite: false })
                {
                    info.Properties.Remove(property);
                }
            }
        }
    }

    /// <summary>What only the database sets, or loads: the place of a part, a line or a set in its session says it.</summary>
    private static readonly HashSet<(Type, string)> Implied =
    [
        (typeof(SessionPart), nameof(SessionPart.SessionId)),
        (typeof(PlannedSet), nameof(PlannedSet.SessionId)),
        (typeof(PartMovement), nameof(PartMovement.PartId)),
        (typeof(PartMovement), nameof(PartMovement.Movement)),
        (typeof(LineQuantity), nameof(LineQuantity.LineId)),
        (typeof(StrengthSet), nameof(StrengthSet.PartId)),
        (typeof(StrengthSet), nameof(StrengthSet.Lift)),
    ];

    /// <summary>The names that the database has (ChalkerDbContext), which are those of <see cref="PartType"/> too.</summary>
    private static readonly (Type Type, string Name)[] PartTypes =
    [
        (typeof(FreeFormPart), "free_form"),
        (typeof(AmrapPart), "amrap"),
        (typeof(ForTimePart), "for_time"),
        (typeof(EmomPart), "emom"),
        (typeof(StrengthPart), "strength"),
        (typeof(AccessoryPart), "accessory"),
        (typeof(RestPart), "rest"),
    ];

    private sealed class DecimalConverter : JsonConverter<decimal>
    {
        public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("decimal", value.ToString("0.############################", CultureInfo.InvariantCulture));
            writer.WriteEndObject();
        }
    }

    /// <summary>A quantity of a line of a benchmark (<see cref="BenchmarkLine"/>) or of a step (<see cref="RunStep"/>).</summary>
    private sealed class CountConverter : JsonConverter<(QuantityUnit Unit, decimal Value)>
    {
        public override (QuantityUnit Unit, decimal Value) Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, (QuantityUnit Unit, decimal Value) value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, new { unit = value.Unit, value = value.Value }, options);
    }

    /// <summary>In UTC as JavaScript writes it; with its offset when it has one, which a rule may read.</summary>
    private sealed class InstantConverter : JsonConverter<DateTimeOffset>
    {
        public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString(value.Offset == TimeSpan.Zero ? "yyyy-MM-dd'T'HH:mm:ss.fff'Z'" : "yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture));
    }

    private sealed class IdConverter(Ids ids) : JsonConverter<Guid>
    {
        public override Guid Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, Guid value, JsonSerializerOptions options)
        {
            if (value == Guid.Empty)
            {
                writer.WriteNullValue();
                return;
            }

            if (ids.Text(value) is { } text)
            {
                writer.WriteStringValue(text);
                return;
            }

            writer.WriteStartObject();
            writer.WriteBoolean("newId", true);
            writer.WriteEndObject();
        }

        public override void WriteAsPropertyName(Utf8JsonWriter writer, Guid value, JsonSerializerOptions options) =>
            writer.WritePropertyName(ids.Text(value) ?? throw new NotSupportedException("An id that the rule made is a key: give a list."));
    }
}
