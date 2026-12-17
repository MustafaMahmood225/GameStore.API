using System.Text.Json.Serialization;

namespace GameStore.Api.Models
{
    // this will make the json serializer convert the enum to a string instead of a number
    [JsonConverter(typeof(JsonStringEnumConverter<OrderStatus>))]
    public enum OrderStatus
    {
        Placed,
        Cancelled
    }
}
