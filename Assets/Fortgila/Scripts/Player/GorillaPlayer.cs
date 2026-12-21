// Gorilla Tag inspired locomotion: move by pushing and swinging your hands
// against world surfaces. No joystick walking. The rig is a kinematic sphere
// that is driven by the velocity produced by hand contact.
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
        public const float CenterOffset = 0.30f;
        public static float IgnoreArmPower = 1.18f;   // settings slider (arm swing power)
        public const float MaxSpeed = 11f;
        public const float Gravity = 16f;

        Rigidbody dummy; // not used: motion is custom kinematic sphere-cast movement

        public void ResetAt(Vector3 pos)
        {
            transform.position = pos;
            velocity = Vector3.zero;
            grounded = true; climbing = false;
        }

        public void Tick(float dt)
        {
            var rig = VRRig.I;
            if (!physicsOn || rig == null) return;
            dt = Mathf.Min(dt, 0.05f);
            if (dt <= 0f) return;

            float now = Time.time;
            Vector3 acc = Vector3.zero;
            int contacts = 0;
            CheckHand(rig.left, ref acc, ref contacts, now);
            CheckHand(rig.right, ref acc, ref contacts, now);
            climbing = contacts > 0 && !grounded;

            if (contacts > 0)
            {
                Vector3 launch = -(acc / contacts) * Mathf.Max(0.1f, IgnoreArmPower);
                if (launch.sqrMagnitude > MaxSpeed * MaxSpeed) launch = launch.normalized * MaxSpeed;
                velocity = Vector3.Lerp(velocity, launch, 0.7f);
                grounded = false;
            }
            else
            {
                velocity.y -= Gravity * dt;
                if (grounded) { velocity.x *= 1f - Mathf.Min(1f, 4f * dt); velocity.z *= 1f - Mathf.Min(1f, 4f * dt); }
                else { velocity.x *= 1f - Mathf.Min(1f, 0.05f * dt); velocity.z *= 1f - Mathf.Min(1f, 0.05f * dt); }
            }

            // Water: float and slow down instead of sinking.
            if (transform.position.y < 0.1f)
            {
                velocity.y = Mathf.Min(velocity.y + 34f * dt, 2.2f);
                velocity.x *= 1f - Mathf.Min(1f, 2.2f * dt);
                velocity.z *= 1f - Mathf.Min(1f, 2.2f * dt);
            }

            if (velocity.sqrMagnitude > MaxSpeed * MaxSpeed * 1.2f) velocity = Vector3.ClampMagnitude(velocity, MaxSpeed);
            topSpeed = Mathf.Max(topSpeed * 0.98f, new Vector2(velocity.x, velocity.z).magnitude);

            MoveWithCollision(velocity * dt);

            // Ground contact.
            Vector3 center = transform.position + Vector3.up * CenterOffset;
            bool wasGrounded = grounded;
            if (contacts == 0 && velocity.y <= 0.6f && Physics.SphereCast(center, Radius, Vector3.down, out RaycastHit gh, 0.22f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                grounded = true;
                if (velocity.y < 0f) velocity.y = 0f;
                float feetY = center.y - gh.distance - Radius;
                if (Mathf.Abs(feetY - transform.position.y) < 0.3f)
                {
                    Vector3 p = transform.position; p.y = feetY; transform.position = p;
                }
            }
            else if (contacts == 0 && velocity.y < -0.6f)
            {
                grounded = false;
            }
            else if (contacts > 0)
            {
                grounded = false;
            }
            if (grounded && !wasGrounded) { /* landing */ }

            // Keep the body under the head so physical walking drags the body along.
            Vector3 hp = rig.cam.transform.position;
            Vector3 flat = hp - transform.position; flat.y = 0f;
            float eyeReach = 2.2f;
            if (flat.magnitude > eyeReach)
            {
                transform.position += flat.normalized * (flat.magnitude - eyeReach);
            }
            // Keep above the world floor.
            if (transform.position.y < -4f) { Vector3 p = transform.position; p.y = -4f; transform.position = p; velocity.y = 0f; }
        }

        void CheckHand(Hand hand, ref Vector3 acc, ref int contacts, float now)
        {
            bool touch = Physics.CheckSphere(hand.worldPos, 0.115f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            hand.touching = touch;
            if (!touch) return;
            contacts++;
            acc += hand.velocity;
            if (hand.velocity.sqrMagnitude > 0.01f) lastSwingTime = now;
        }

        void MoveWithCollision(Vector3 delta)
        {
            float remaining = delta.magnitude;
            if (remaining < 1e-5f) return;
            Vector3 dir = delta / remaining;
            Vector3 pos = transform.position;
            int guard = 0;
            while (remaining > 1e-6f && guard++ < 5)
            {
                float step = Mathf.Min(remaining, 0.3f);
                Vector3 center = pos + Vector3.up * CenterOffset;
                if (Physics.SphereCast(center, Radius, dir, out RaycastHit hit, step, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                {
                    pos += dir * Mathf.Max(0f, hit.distance - 0.005f);
                    remaining -= step;
                    // Slide remaining motion along the surface.
                    Vector3 slide = Vector3.ProjectOnPlane(dir, hit.normal);
                    float into = Vector3.Dot(velocity, -hit.normal);
                    if (into > 0f) velocity += hit.normal * into * 0.95f;
                    if (slide.sqrMagnitude < 1e-4f) { break; }
                    dir = slide.normalized;
                    remaining *= slide.magnitude;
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
