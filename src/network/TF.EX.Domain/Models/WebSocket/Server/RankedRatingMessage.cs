using System.Runtime.Serialization;

namespace TF.EX.Domain.Models.WebSocket.Server
{
    [DataContract]
    public class RankedRatingMessage
    {
        [DataMember(Name = "RankedRating")]
        public RankedRating RankedRating { get; set; } = new RankedRating();
    }

    [DataContract]
    public class RankedRating
    {
        [DataMember(Name = "rating")]
        public int? Rating { get; set; }

        [DataMember(Name = "rank")]
        public int? Rank { get; set; }

        [DataMember(Name = "series_left")]
        public int SeriesLeft { get; set; }
    }
}
