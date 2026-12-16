namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Fixed-size ring buffer of one-second buckets; reports the average per second over the
    /// window. Allocation-free after construction.
    /// </summary>
    public sealed class RollingRate
    {
        private readonly double[] _buckets;
        private int _head;
        private float _bucketTime;
        private double _sum;
        private int _filled;

        public RollingRate(int seconds)
        {
            _buckets = new double[seconds < 1 ? 1 : seconds];
        }

        public void Add(double amount)
        {
            _buckets[_head] += amount;
            _sum += amount;
        }

        public void Advance(float dt)
        {
            _bucketTime += dt;
            while (_bucketTime >= 1f)
            {
                _bucketTime -= 1f;
                _head = (_head + 1) % _buckets.Length;
                _sum -= _buckets[_head];
                _buckets[_head] = 0;
                if (_filled < _buckets.Length) _filled++;
            }
        }

        /// <summary>Average amount per second over the window (uses elapsed time early on).</summary>
        public double PerSecond
        {
            get
            {
                float seconds = _filled + _bucketTime;
                if (seconds < 5f) seconds = 5f;
                if (seconds > _buckets.Length) seconds = _buckets.Length;
                return _sum / seconds;
            }
        }

        public double PerMinute => PerSecond * 60.0;

        /// <summary>Seeds the window with a steady rate (used after loading a save).</summary>
        public void Prime(double perSecond)
        {
            for (int i = 0; i < _buckets.Length; i++) _buckets[i] = perSecond;
            _sum = perSecond * _buckets.Length;
            _filled = _buckets.Length;
            _bucketTime = 0f;
        }
    }
}
