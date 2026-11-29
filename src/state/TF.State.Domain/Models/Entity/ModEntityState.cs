using MessagePack;

namespace TF.State.Domain.Models.Entity
{
    [MessagePackObject]
    public class ModEntityState
    {
        [Key(0)]
        public double ActualDepth { get; set; }

        [Key(1)]
        public byte[] Data { get; set; }
    }
}
