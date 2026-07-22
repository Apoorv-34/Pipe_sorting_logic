using System.Collections.Generic;
using PipeSorting.Data;

namespace PipeSorting.Data
{
    [System.Serializable]
    public class TubeData
    {
        // Variable slots per tube. 
        // slots[0] is the bottom slot, slots[Count-1] is the top slot.
        public List<BallColor> slots = new List<BallColor>();

        public TubeData Clone()
        {
            return new TubeData { slots = new List<BallColor>(this.slots) };
        }
    }
}
