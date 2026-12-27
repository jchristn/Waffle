namespace Waffle.Ranking
{
    using System.Collections.Generic;

    /// <summary>
    /// A ranking with ties.
    /// </summary>
    public class RankingResult
    {
        private List<RankedModel> _Models = new List<RankedModel>();
        private List<RankingPair> _Pairs = new List<RankingPair>();

        /// <summary>
        /// Every model once: those with a rank first, by pool and score, then the others by name.
        /// </summary>
        public List<RankedModel> Models
        {
            get { return _Models; }
            set { _Models = value ?? new List<RankedModel>(); }
        }

        /// <summary>
        /// Every pair of models in the same pool.
        /// </summary>
        public List<RankingPair> Pairs
        {
            get { return _Pairs; }
            set { _Pairs = value ?? new List<RankingPair>(); }
        }
    }
}
