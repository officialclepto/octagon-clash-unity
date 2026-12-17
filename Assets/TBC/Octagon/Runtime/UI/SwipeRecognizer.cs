using UnityEngine;

namespace TBC.Octagon
{
    public enum Gesture { None, Tap, Up, Down, Left, Right }

    /// <summary>
    /// One-finger strike gestures for the SWIPE control scheme. Positions are canvas units (screen pixels / canvas scale), so
    /// the feel is the same on every screen size.
    /// Tap = jab · swipe up = cross · swipe left or right = hook · swipe down = uppercut · touch and hold still = block.
    /// A swipe fires the moment it crosses the threshold (no waiting for the finger to lift) and then re-arms from the
    /// current point, so one continuous drag (up, then across) throws a combination.
    /// </summary>
    public sealed class SwipeRecognizer
    {
        public float threshold = 54f;   // travel that fires a swipe
        public float tapTravel = 24f;   // a tap may wander this far
        public float tapTime = .25f;    // and must lift within this time
        public float holdTime = .19f;   // still this long: block
        Vector2 origin, start;
        float t0;
        bool fired;

        public bool Active { get; private set; }
        public bool Holding { get; private set; }
        public int Fired { get; private set; }

        public void Begin(Vector2 p, float t)
        {
            Active = true; origin = start = p; t0 = t; fired = false; Holding = false; Fired = 0;
        }

        public Gesture Move(Vector2 p, float t)
        {
            if (!Active) return Gesture.None;
            Vector2 d = p - origin;
            if (d.magnitude >= threshold)
            {
                fired = true; Holding = false; origin = p; Fired++;
                return Classify(d);
            }
            if (!fired && !Holding && t - t0 >= holdTime && (p - start).magnitude < tapTravel) Holding = true;
            return Gesture.None;
        }

        public Gesture End(Vector2 p, float t)
        {
            if (!Active) return Gesture.None;
            Active = false;
            bool wasHolding = Holding;
            Holding = false;
            if (wasHolding) return Gesture.None;
            Vector2 d = p - origin;
            if (!fired && t - t0 <= tapTime && (p - start).magnitude < tapTravel) return Gesture.Tap;
            // a fast flick can lift before a frame sees it cross the line: accept it at 70 % of the threshold
            if (d.magnitude >= threshold * .7f) { Fired++; return Classify(d); }
            return Gesture.None;
        }

        public void Cancel() { Active = false; Holding = false; }

        static Gesture Classify(Vector2 d) =>
            Mathf.Abs(d.x) > Mathf.Abs(d.y) ? (d.x > 0 ? Gesture.Right : Gesture.Left) : (d.y > 0 ? Gesture.Up : Gesture.Down);
    }
}
