// Gorilla Tag style locomotion (rebuilt, session 6):
//  - gravity ALWAYS runs; a resting / jittering hand never suspends the body
//  - only a hand that really moves on a surface pushes (fast down push = jump)
//  - GRIP on a wall/tree/building holds and climbs; no grip = you slide down
//  - standing ground assist: low hand swings near the floor push off the ground
//  - ray-based ground detection (works on slopes and build pieces) + sphere body
//  - momentum in the air, strong friction on the ground, water floats
//  - safe respawn if the body ends up below the terrain / outside the world
using UnityEngine;

namespace Fortgila
{
    public class GorillaPlayer : MonoBehaviour
    {
        public Vector3 velocity;
        public bool grounded;
        public bool climbing;      // actively pushing/climbing on a vertical surface
        public bool gripping;      // holding a vertical surface with GRIP
        public bool physicsOn = true;
        public float lastSwingTime = -10f;
        public float topSpeed;
        public float airTime;
        public float lastGroundY;

        // Session 9: the ground-contact hitbox is the body sphere used for wall collisions
        // and ground contact checks. It was r 0.30 m with its center 0.30 m above the feet
        // (a 0.60 m wide, 0.60 m tall sphere). It is now HALF size: r 0.15 m, center 0.15 m
        // above the feet, so it still sits on the ground right under the player. Hand
        // spheres (HandRadius) are not changed.
        public const float Radius = 0.15f;            // was 0.30
        public const float CenterOffset = 0.15f;      // was 0.30; body sphere center above the feet
        public const float MaxSpeed = 12f;
        public const float Gravity = 18f;
        public const float HandRadius = 0.115f;
        public static float IgnoreArmPower = 1.18f;   // settings slider (arm swing power)

        public const float MinPushSpeed = 0.35f;      // a hand slower than this does not push
        public const float MaxPushSpeed = 9f;
        // Session 8: standing players could not move. Real hand height while standing is
        // waist / hip height (about 0.85 - 1.15 m above the feet), so the old window
        // (full assist below 0.62 m) almost never fired and the virtual hands could not
        // reach the floor. Arm swings now count as ground pushes from natural standing
        // height: full power at hip height and below, fading out near the shoulders.
        public const float GroundReach = 1.10f;        // full ground assist at or below this hand height above the feet
        public const float GroundAssistReach = 1.55f;  // moving hands below this height count as a floor push (standing players)
        public const float JumpSpeed = 1.70f;          // upward launch speed needed to leave the ground (a normal down stroke)

        public int respawnCount;
        public int groundPushes, wallPushes;
        Vector3 lastSafePos;
        float nextSafeAt;
        bool hasSafePos;

        public void ResetAt(Vector3 pos)
        {
            transform.position = pos;
            velocity = Vector3.zero;
            grounded = true; climbing = false; gripping = false;
            airTime = 0f;
            lastSafePos = pos; hasSafePos = true;
        }

        public void Tick(float dt)
        {
            var rig = VRRig.I;
            if (!physicsOn || rig == null) return;
            dt = Mathf.Clamp(dt, 0.0005f, 0.04f);
            // Hand anchors moved this frame in VRRig.Tick: make the physics queries
            // below (hand contact, ground ray, body sphere) see the current poses.
            Physics.SyncTransforms();

            float now = Time.time;
            Vector3 pos = transform.position;
            float terrainY = Island.HeightAt(pos.x, pos.z);
            float floorY = Mathf.Max(terrainY, Island.WaterLevel);
            bool deepWater = pos.y < 0.15f && terrainY < -0.4f;

            // ---- 1. Hand contacts / pushes ----
            Vector3 push = Vector3.zero;
            int contacts = 0, wallContacts = 0;
            bool gripHold = false;
            float bestSpeed = 0f;
            CheckHand(rig.left, ref push, ref contacts, ref wallContacts, ref gripHold, ref bestSpeed);
            CheckHand(rig.right, ref push, ref contacts, ref wallContacts, ref gripHold, ref bestSpeed);
            gripping = gripHold && wallContacts > 0;
            climbing = wallContacts > 0;
            bool pushing = contacts > 0;

            // ---- 2. Velocity ----
            if (pushing)
            {
                // Body moves opposite to the hand motion on the surface (Gorilla Tag rule).
                Vector3 launch = -(push / contacts) * Mathf.Max(0.1f, IgnoreArmPower);
                bool wall = wallContacts > 0;
                if (launch.y > JumpSpeed)
                {
                    // Fast down stroke: jump (boosted and capped).
                    launch.y = Mathf.Min(launch.y * 1.7f, 9.0f);
                    grounded = false;
                }
                else if (wall && launch.y > 0.35f)
                {
                    // Pulling down on a wall climbs up (Gorilla Tag climbing).
                    launch.y = Mathf.Min(launch.y * 1.15f, 6.5f);
                    grounded = false;
                }
                else if (grounded)
                {
                    // Normal arm swings while standing only move along the floor, never hop.
                    launch.y = 0f;
                }
                if (launch.sqrMagnitude > MaxSpeed * MaxSpeed) launch = launch.normalized * MaxSpeed;
                // Ground pushes react fast (snappy jump); wall climbs are smoother.
                float blend = wallContacts > 0 && wallContacts == contacts ? 0.6f : 0.8f;
                velocity = Vector3.Lerp(velocity, launch, blend);
                if (bestSpeed > 0.4f) lastSwingTime = now;
                // small friction while pushing along the ground, no friction in the air
                float damp = grounded ? 2.5f : 0.12f;
                float k = 1f - Mathf.Exp(-damp * dt);
                velocity.x *= 1f - k; velocity.z *= 1f - k;
            }
            else if (gripping)
            {
                // Hanging on a wall with GRIP: slow slide, hands hold the body.
                velocity.y = Mathf.Max(velocity.y - Gravity * 0.2f * dt, -1.5f);
                float k = 1f - Mathf.Exp(-8f * dt);
                velocity.x *= 1f - k; velocity.z *= 1f - k;
            }
            else
            {
                // Gravity always runs when nothing is pushing the body.
                if (!grounded)
                {
                    velocity.y -= Gravity * dt;
                    float k = 1f - Mathf.Exp(-0.15f * dt);
                    velocity.x *= 1f - k; velocity.z *= 1f - k;
                }
                else
                {
                    if (velocity.y < 0f) velocity.y = 0f;
                    float k = 1f - Mathf.Exp(-10f * dt);
                    velocity.x *= 1f - k; velocity.z *= 1f - k;
                }
            }

            if (deepWater)
            {
                velocity.y = Mathf.Min(velocity.y + 34f * dt, 2.2f);
                velocity.x *= 1f - Mathf.Min(1f, 2.2f * dt);
                velocity.z *= 1f - Mathf.Min(1f, 2.2f * dt);
            }
            if (velocity.y < -28f) velocity.y = -28f;
            if (velocity.sqrMagnitude > MaxSpeed * MaxSpeed * 1.25f) velocity = Vector3.ClampMagnitude(velocity, MaxSpeed);
            topSpeed = Mathf.Max(topSpeed * 0.98f, new Vector2(velocity.x, velocity.z).magnitude);

            // ---- 3. Move & collide ----
            PushOutOfGeometry();
            MoveWithCollision(velocity * dt);
            GroundCheck(dt, floorY);

            // Soft floor of last resort: never sink more than a few cm into the terrain height field.
            pos = transform.position;
            float solidY = floorY - 0.02f;
            if (pos.y < solidY && pos.y > solidY - 0.8f && velocity.y <= 0.01f)
            {
                pos.y = solidY;
                transform.position = pos;
                if (velocity.y < 0f) velocity.y = 0f;
                grounded = true; airTime = 0f;
            }

            // Keep the body under the head so physical roomscale walking drags the body
            // along (XZ only, never Y). Short leash so the body never trails 2 m behind.
            Vector3 hp = rig.cam.transform.position;
            Vector3 flat = hp - transform.position; flat.y = 0f;
            const float eyeReach = 0.62f;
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

        void CheckHand(Hand hand, ref Vector3 push, ref int contacts, ref int wallContacts, ref bool gripHold, ref float bestSpeed)
        {
            Vector3 hp = hand.worldPos;
            bool touch = Physics.CheckSphere(hp, HandRadius, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            Vector3 n = Vector3.up;
            bool haveNormal = false;
            if (touch)
            {
                var cols = Physics.OverlapSphere(hp, HandRadius + 0.04f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                for (int i = 0; i < cols.Length; i++)
                {
                    Vector3 cp = cols[i].ClosestPoint(hp);
                    Vector3 d = hp - cp;
                    float m = d.magnitude;
                    if (m < 0.02f || m >= best) continue;
                    best = m; n = d / m; haveNormal = true;
                }
            }
            float aboveFeet = hp.y - transform.position.y;
            float gain = 1f;
            // Standing ground assist: a low moving hand near the floor counts as a ground push even
            // without touching geometry, so a standing player can push the air near the floor to
            // walk / jump. Full strength at knee height and below, fading out at waist height.
            if (!touch && grounded && !climbing && !gripping && aboveFeet < GroundAssistReach && aboveFeet > -0.35f)
            {
                gain = Mathf.Clamp01((GroundAssistReach - aboveFeet) / (GroundAssistReach - GroundReach));
                if (gain > 0.03f) { touch = true; n = Vector3.up; haveNormal = true; }
            }
            hand.touching = touch;
            if (!touch || !haveNormal) return;

            Vector3 hv = hand.velocity;
            float speed = hv.magnitude;
            if (speed > MaxPushSpeed) { hv *= MaxPushSpeed / speed; speed = MaxPushSpeed; }

            if (n.y > 0.55f)
            {
                // Floor / top of a surface: only a moving hand pushes. A resting hand does nothing,
                // so tracking jitter can never suspend gravity or keep the player hovering.
                if (speed < MinPushSpeed) return;
                push += hv * gain; contacts++; groundPushes++;
                if (speed > bestSpeed) bestSpeed = speed;
                return;
            }

            // Vertical surface (wall, tree, rock, building).
            if (hand.grip)
            {
                // GRIP holds the surface; move the hand to climb, keep it still to hang.
                wallContacts++;
                gripHold = true;
                if (speed >= MinPushSpeed) { push += hv; if (speed > bestSpeed) bestSpeed = speed; wallPushes++; }
                contacts++;          // push = 0 while hanging still -> velocity goes to zero, no gravity
                return;
            }
            if (speed < MinPushSpeed) return;   // resting hand on a wall without grip: ignore
            push += hv; contacts++; wallContacts++; wallPushes++;
            if (speed > bestSpeed) bestSpeed = speed;
        }

        // If the body sphere overlaps world geometry, push it out along the closest normal.
        void PushOutOfGeometry()
        {
            Vector3 center = transform.position + Vector3.up * CenterOffset;
            var cols = Physics.OverlapSphere(center, Radius * 0.96f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < cols.Length && i < 4; i++)
            {
                Vector3 cp = cols[i].ClosestPoint(center);
                Vector3 d = center - cp;
                float m = d.magnitude;
                if (m < 0.001f) continue;
                d /= m;
                // Walkable ground (floor, slope) is handled by GroundCheck. Pushing the
                // body sphere out of uneven terrain lifted the player every frame and
                // made the body hover / shake on the ground.
                if (d.y > 0.55f) continue;
                float pen = Radius - m;
                if (pen > 0f)
                {
                    float step = Mathf.Min(pen, 0.25f);
                    transform.position += d * step;
                    center += d * step;
                    float into = Vector3.Dot(velocity, -d);
                    if (into > 0f) velocity += d * into;
                }
            }
        }

        // Ground detection: a downward ray from the body center. Robust on slopes, build
        // pieces and when the sphere slightly overlaps the floor (the old SphereCast failed there).
        void GroundCheck(float dt, float floorY)
        {
            Vector3 pos = transform.position;
            lastGroundY = floorY;
            bool hitGround = false;
            float feetY = floorY;

            if (velocity.y <= 0.9f)
            {
                Vector3 origin = pos + Vector3.up * 0.45f;
                // Physics surface first (build pieces, props, terrain collider), height field as fallback.
                if (Physics.Raycast(origin, Vector3.down, out RaycastHit gh, 0.95f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                {
                    if (gh.point.y <= pos.y + 0.18f) { hitGround = true; feetY = gh.point.y; }
                }
                if (!hitGround && pos.y - floorY >= -0.05f && pos.y - floorY <= 0.45f)
                {
                    hitGround = true; feetY = floorY;
                }
            }

            if (hitGround)
            {
                bool wasGrounded = grounded;
                grounded = true; airTime = 0f;
                if (velocity.y < 0f) velocity.y = 0f;
                float gap = pos.y - feetY;
                if (gap > 0.005f && gap < 0.50f)
                {
                    // Stick to the floor: land softly and follow down-slopes without bouncing.
                    pos.y = feetY;
                    transform.position = pos;
                }
                else if (gap < -0.02f && gap > -0.3f)
                {
                    // Walking up a slope: lift onto the surface.
                    pos.y = feetY;
                    transform.position = pos;
                }
                if (!wasGrounded && gap > 0.02f)
                {
                    // Landing.
                }
            }
            else
            {
                grounded = false;
                airTime += dt;
            }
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
            grounded = true; climbing = false; gripping = false; airTime = 0f;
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
                if (Physics.SphereCast(center, Radius, dir, out RaycastHit hit, step, Layers.WorldMask, QueryTriggerInteraction.Ignore) && hit.normal.y <= 0.55f)
                {
                    pos += dir * Mathf.Max(0f, hit.distance - 0.01f);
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
