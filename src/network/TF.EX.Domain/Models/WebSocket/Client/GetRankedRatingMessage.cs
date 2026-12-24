using System.Runtime.Serialization;

namespace TF.EX.Domain.Models.WebSocket.Client
{
    [DataContract]
    public class GetRankedRatingMessage
    {
        [DataMember(Name = "GetRankedRating")]
        public GetRankedRating GetRankedRating { get; set; } = new GetRankedRating();
    }

    [DataContract]
    public class GetRankedRating
    {

    }
}
