// Gorilla Tag style locomotion, rebuilt:
//  - push off the ground with your hands (fast downward push = jump)
//  - push off walls, trees, buildings; swing both arms to build speed
//  - grab a wall with GRIP to climb (hands stick, body follows the hands)
//  - momentum is kept in the air, strong friction on the ground stops sliding
//  - kinematic sphere body with sub-stepped sphere-cast collision and overlap push-out
//  - safe respawn: if the body ends up below the terrain / outside the world it is
//    put back on solid ground (never falls through the map forever)
using UnityEngine;

namespace Fortgila
{
    public class GorillaPlayer : MonoBehaviour
    {
        public Vector3 velocity;
        public bool grounded;
        public bool climbing;
        public bool physicsOn = true;
        public float lastSwingTime = -10f;
        public float topSpeed;

        public const float Radius = 0.30f;
        public const float CenterOffset = 0.30f;      // body sphere center above the feet
        public const float MaxSpeed = 12f;
        public const float Gravity = 18f;
        public const float HandRadius = 0.115f;
        public static float IgnoreArmPower = 1.18f;   // settings slider (arm swing power)

        public int respawnCount;
        Vector3 lastSafePos;
        float nextSafeAt;
        bool hasSafePos;

        public void ResetAt(Vector3 pos)
        {
            transform.position = pos;
            velocity = Vector3.zero;
            grounded = true; climbing = false;
            lastSafePos = pos; hasSafePos = true;
        }

        public void Tick(float dt)
        {
            var rig = VRRig.I;
            if (!physicsOn || rig == null) return;
            dt = Mathf.Min(dt, 0.05f);
            if (dt <= 0f) return;

            float now = Time.time;
            Vector3 push = Vector3.zero;
            int contacts = 0, wallContacts = 0;
            bool gripping = false;
            CheckHand(rig.left, ref push, ref contacts, ref wallContacts, ref gripping, now);
            CheckHand(rig.right, ref push, ref contacts, ref wallContacts, ref gripping, now);
            climbing = wallContacts > 0;

            if (contacts > 0)
            {
                // Body moves opposite to the hand motion on the surface (push / swing / climb).
                Vector3 launch = -(push / contacts) * Mathf.Max(0.1f, IgnoreArmPower);
                if (launch.sqrMagnitude > MaxSpeed * MaxSpeed) launch = launch.normalized * MaxSpeed;
                // Ground pushes react faster (snappy jump); wall climbs are smoother.
                float blend = wallContacts > 0 && wallContacts == contacts ? 0.6f : 0.8f;
                velocity = Vector3.Lerp(velocity, launch, blend);
                if (wallContacts == 0) grounded = false;
                if (launch.y > 2.0f) grounded = false;
                if (handSpeed > 0.4f) lastSwingTime = now;
            }
            else
            {
                // Gravity (lighter while gripping a wall = slow slide down at worst).
                velocity.y -= Gravity * (gripping && climbing ? 0.15f : 1f) * dt;
                // Friction: strong on the ground so the player does not slide, very light in the air.
                float damp = grounded ? 9f : (gripping && climbing ? 5f : 0.12f);
                float k = 1f - Mathf.Exp(-damp * dt);
                velocity.x *= 1f - k; velocity.z *= 1f - k;
                if (gripping && climbing && velocity.y < -1.2f) velocity.y = -1.2f;
            }

            // Water: float and slow down instead of sinking.
            if (transform.position.y < 0.1f)
            {
                velocity.y = Mathf.Min(velocity.y + 34f * dt, 2.2f);
                velocity.x *= 1f - Mathf.Min(1f, 2.2f * dt);
                velocity.z *= 1f - Mathf.Min(1f, 2.2f * dt);
            }

            if (velocity.sqrMagnitude > MaxSpeed * MaxSpeed * 1.25f) velocity = Vector3.ClampMagnitude(velocity, MaxSpeed);
            topSpeed = Mathf.Max(topSpeed * 0.98f, new Vector2(velocity.x, velocity.z).magnitude);

            PushOutOfGeometry();
            MoveWithCollision(velocity * dt);
            GroundCheck(now);

            // Keep the body under the head so physical walking drags the body along.
            Vector3 hp = rig.cam.transform.position;
            Vector3 flat = hp - transform.position; flat.y = 0f;
            float eyeReach = 2.2f;
            if (flat.magnitude > eyeReach) transform.position += flat.normalized * (flat.magnitude - eyeReach);

            // Remember a safe standing spot.
            if (grounded && now >= nextSafeAt)
            {
                nextSafeAt = now + 0.5f;
                float g = Island.HeightAt(transform.position.x, transform.position.z);
                if (transform.position.y > Mathf.Max(g, Island.WaterLevel) - 0.5f)
                {
                    lastSafePos = transform.position; hasSafePos = true;
                }
            }
            SafeRespawnCheck();
        }

        float handSpeed;

        void CheckHand(Hand hand, ref Vector3 push, ref int contacts, ref int wallContacts, ref bool gripping, float now)
        {
            bool touch = Physics.CheckSphere(hand.worldPos, HandRadius, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            hand.touching = touch;
            if (!touch) return;
            contacts++;
            Vector3 n = Vector3.up;
            var cols = Physics.OverlapSphere(hand.worldPos, HandRadius + 0.03f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < cols.Length; i++)
            {
                Vector3 cp = cols[i].ClosestPoint(hand.worldPos);
                Vector3 d = hand.worldPos - cp;
                float m = d.magnitude;
                if (m < 0.06f) continue;
                if (m < best) { best = m; n = d / m; }
            }
            if (n.y > 0.5f)
            {
                // Ground push. Fast down motion becomes a jump.
                Vector3 hv = hand.velocity;
                if (hv.sqrMagnitude > 100f) hv = hv.normalized * 10f;
                push += hv;
                handSpeed = hv.magnitude;
            }
            else
            {
                wallContacts++;
                if (hand.grip) gripping = true;
                Vector3 hv = hand.velocity;
                if (hv.sqrMagnitude > 100f) hv = hv.normalized * 10f;
                push += hv;
                handSpeed = hv.magnitude;
            }
        }

        // If the body sphere overlaps world geometry, push it out along the closest normal.
        void PushOutOfGeometry()
        {
            Vector3 center = transform.position + Vector3.up * CenterOffset;
            var cols = Physics.OverlapSphere(center, Radius, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < cols.Length && i < 4; i++)
            {
                Vector3 cp = cols[i].ClosestPoint(center);
                Vector3 d = center - cp;
                float m = d.magnitude;
                if (m < 0.001f) d = Vector3.up;
                else d /= m;
                float pen = Radius - m;
                if (pen > 0f)
                {
                    transform.position += d * Mathf.Min(pen, 0.25f);
                    center += d * Mathf.Min(pen, 0.25f);
                    float into = Vector3.Dot(velocity, -d);
                    if (into > 0f) velocity += d * into;
                }
            }
        }

        void GroundCheck(float now)
        {
            Vector3 center = transform.position + Vector3.up * CenterOffset;
            float r = Radius * 0.92f;
            Vector3 origin = center + Vector3.up * 0.10f;
            bool wasGrounded = grounded;
            if (climbing) { grounded = false; return; }
            if (velocity.y <= 0.8f && Physics.SphereCast(origin, r, Vector3.down, out RaycastHit gh, 0.28f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                grounded = true;
                if (velocity.y < 0f) velocity.y = 0f;
                float feetY = origin.y - gh.distance - r;
                if (Mathf.Abs(feetY - transform.position.y) < 0.35f)
                {
                    Vector3 p = transform.position; p.y = feetY; transform.position = p;
                }
            }
            else if (velocity.y < -0.8f)
            {
                grounded = false;
            }
            if (grounded && !wasGrounded) { /* landing: keep horizontal momentum */ }
        }

        // Last line of defence against the "fell through the map" bug.
        void SafeRespawnCheck()
        {
            Vector3 p = transform.position;
            if (!float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z) && !float.IsInfinity(p.x) && !float.IsInfinity(p.y) && !float.IsInfinity(p.z))
            {
                float floorY = Mathf.Max(Island.HeightAt(p.x, p.z), Island.WaterLevel);
                if (p.y >= floorY - 2.5f && p.y > -8f && Mathf.Abs(p.x) < Island.Half + 40f && Mathf.Abs(p.z) < Island.Half + 40f) return;
            }
            Respawn("fell outside the world");
        }

        public void Respawn(string reason)
        {
            Vector3 target;
            if (float.IsNaN(transform.position.x) || float.IsNaN(transform.position.z) || Mathf.Abs(transform.position.x) > Island.Half + 20f || Mathf.Abs(transform.position.z) > Island.Half + 20f)
            {
                target = hasSafePos ? lastSafePos : Island.SafeSpawn(0f, 0f, 0.4f);
            }
            else
            {
                target = Island.SafeSpawn(transform.position.x, transform.position.z, 0.4f);
            }
            transform.position = target;
            velocity = Vector3.zero;
            grounded = true; climbing = false;
            respawnCount++;
            Debug.Log("[Fortgila] safe respawn (" + reason + ") -> " + target.ToString("0.0") + " ground=" + Island.HeightAt(target.x, target.z).ToString("0.00") + " count=" + respawnCount);
        }

        void MoveWithCollision(Vector3 delta)
        {
            float remaining = delta.magnitude;
            if (remaining < 1e-5f) return;
            Vector3 dir = delta / remaining;
            Vector3 pos = transform.position;
            int guard = 0;
            while (remaining > 1e-6f && guard++ < 6)
            {
                float step = Mathf.Min(remaining, 0.2f);
                Vector3 center = pos + Vector3.up * CenterOffset;
                if (Physics.SphereCast(center, Radius, dir, out RaycastHit hit, step, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                {
                    pos += dir * Mathf.Max(0f, hit.distance - 0.01f);
                    // Slide the rest of the motion along the surface.
                    Vector3 slide = Vector3.ProjectOnPlane(dir, hit.normal);
                    float into = Vector3.Dot(velocity, -hit.normal);
                    if (into > 0f) velocity += hit.normal * into * 0.95f;
                    if (slide.sqrMagnitude < 1e-4f) break;
                    remaining = Mathf.Max(0f, remaining - step) * slide.magnitude;
                    dir = slide.normalized;
                }
                else
                {
                    pos += dir * step;
                    remaining -= step;
                }
            }
            transform.position = pos;
        }
    }
}
