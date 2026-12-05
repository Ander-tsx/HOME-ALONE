using HomeAlone.Core;
using HomeAlone.Player;
using UnityEngine;

namespace HomeAlone.Combat
{
    /// <summary>
    /// The easter-egg gun. At the start of every run it hides itself at a random candidate spot
    /// (children of <see cref="spotsRoot"/>), lying on whatever surface is below that spot.
    /// </summary>
    public class WeaponPickup : MonoBehaviour, IInteractable
    {
        [Tooltip("Empty transforms marking places where the gun may be hidden. One is chosen at random.")]
        public Transform spotsRoot;
        [Tooltip("The gun model used both in the world and as the view model.")]
        public GameObject modelPrefab;
        public Vector3 markerOffset = new Vector3(0f, 0.18f, 0f);
        [Tooltip("Euler rotation that lays the model flat on a surface.")]
        public Vector3 lyingEuler = new Vector3(0f, 0f, 90f);

        public Vector3 MarkerPosition => transform.position + markerOffset;
        public static Vector3 HiddenAt { get; private set; }

        GameObject worldModel;

        void Start()
        {
            Place();
        }

        void Place()
        {
            if (spotsRoot == null || spotsRoot.childCount == 0 || modelPrefab == null) return;
            var spot = spotsRoot.GetChild(Random.Range(0, spotsRoot.childCount));

            Vector3 from = spot.position + Vector3.up * 0.9f;
            Vector3 point = spot.position;
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 2.5f, BloodSystem.SurfaceMask, QueryTriggerInteraction.Ignore))
                point = hit.point;

            transform.position = point;
            worldModel = Instantiate(modelPrefab, transform);
            foreach (var c in worldModel.GetComponentsInChildren<Collider>()) Destroy(c);
            PlayerGun.FixMaterials(worldModel);
            worldModel.transform.localPosition = Vector3.zero;
            worldModel.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Quaternion.Euler(0f, 0f, 90f) * Quaternion.Euler(-90f, 0f, 0f);

            // sit exactly on the surface
            var rs = worldModel.GetComponentsInChildren<Renderer>();
            Bounds b = new Bounds(); bool f = true;
            foreach (var r in rs) { if (f) { b = r.bounds; f = false; } else b.Encapsulate(r.bounds); }
            worldModel.transform.position += new Vector3(0f, point.y - b.min.y + 0.004f, 0f);
            HiddenAt = point;
            InteractableRegistry.Register(this);
        }

        void OnDisable() { InteractableRegistry.Unregister(this); }

        public bool CanInteract(FirstPersonPlayer player)
        {
            var gm = GameManager.Instance;
            return gm != null && (gm.State == GameState.Prep || gm.State == GameState.Raid);
        }

        public void Interact(FirstPersonPlayer player)
        {
            var gun = player.GetComponent<PlayerGun>();
            if (gun == null) gun = player.gameObject.AddComponent<PlayerGun>();
            gun.Acquire(modelPrefab);
            InteractableRegistry.Unregister(this);
            Destroy(gameObject);
        }
    }
}
