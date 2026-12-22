// Debug-only helper for test builds: shows the player's collision shapes so
// their sizes and positions can be inspected, and logs an audit of every
// collider on the player rig.
//
// Collider audit result: the player has NO Unity colliders, no Rigidbody and
// no CharacterController. Locomotion uses code shapes in GorillaPlayer:
//   - body sphere (ground-contact hitbox): radius 0.15 m, center 0.15 m above the feet
//     (session 9: halved from r 0.30 m / center 0.30 m)
//   - hand spheres: radius 0.115 m each, at the tracked hand positions
// So the theory that an oversized chest collider pushes the player up is not
// correct: there is no chest collider at all.
using UnityEngine;

namespace Fortgila
{
    public class PlayerColliderDebug : MonoBehaviour
    {
        GameObject bodyGo, handL, handR;

        public static void Attach(GameObject rigGo)
        {
            if (rigGo == null || rigGo.GetComponent<PlayerColliderDebug>() != null) return;
            rigGo.AddComponent<PlayerColliderDebug>();
        }

        void Start()
        {
            Material mat = Island.MakeUnlit("PlayerColDebugMat", new Color(1f, 0.25f, 0.2f), true, 0.28f);
            bodyGo = MakeSphere("BodySphereDebug", GorillaPlayer.Radius * 2f, mat);
            handL = MakeSphere("HandLSphereDebug", GorillaPlayer.HandRadius * 2f, mat);
            handR = MakeSphere("HandRSphereDebug", GorillaPlayer.HandRadius * 2f, mat);
            Audit();
        }

        static GameObject MakeSphere(string name, float diameter, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.localScale = Vector3.one * diameter;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        void Audit()
        {
            var rig = VRRig.I != null ? VRRig.I : GetComponent<VRRig>();
            Transform root = rig != null ? rig.transform : transform;
            var cols = root.GetComponentsInChildren<Collider>(true);
            int playerCols = 0, uiCols = 0;
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i].gameObject.layer == Layers.UI) uiCols++;      // menu/HUD canvases are children of the rig
                else if (cols[i].gameObject.layer == Layers.World || cols[i].gameObject.layer == Layers.Pickup || cols[i].gameObject.layer == Layers.Player) playerCols++;
            }
            var rbs = root.GetComponentsInChildren<Rigidbody>(true);
            var ccs = root.GetComponentsInChildren<CharacterController>(true);
            Debug.Log("[FortgilaTest] COLLIDERS playerColliders=" + playerCols + " uiPanelColliders=" + uiCols + " rigidbodies=" + rbs.Length + " charControllers=" + ccs.Length +
                      " chestCollider=none bodySphere=r" + GorillaPlayer.Radius.ToString("0.00") +
                      " centerOffset=" + GorillaPlayer.CenterOffset.ToString("0.00") +
                      " handSphere=r" + GorillaPlayer.HandRadius.ToString("0.000") +
                      " playerOnWorldLayer=" + (root.gameObject.layer == Layers.World) +
                      " worldMask=" + Layers.WorldMask);
        }

        void LateUpdate()
        {
            var rig = VRRig.I;
            if (rig == null) return;
            bool show = GameManager.I != null && GameManager.I.state == GameState.Playing;
            if (bodyGo != null && bodyGo.activeSelf != show) bodyGo.SetActive(show);
            if (handL != null && handL.activeSelf != show) handL.SetActive(show);
            if (handR != null && handR.activeSelf != show) handR.SetActive(show);
            if (!show) return;
            bodyGo.transform.position = rig.transform.position + Vector3.up * GorillaPlayer.CenterOffset;
            handL.transform.position = rig.left.worldPos;
            handR.transform.position = rig.right.worldPos;
        }
    }
}
