using System.Collections;
using UnityEngine;

namespace HomeAlone.Core
{
    /// <summary>Drives the black van from a start point to the driveway during the intro.</summary>
    public class VanArrival : MonoBehaviour
    {
        public Transform start;
        public Transform end;
        public float duration = 6f;

        public void Begin()
        {
            if (start == null || end == null) return;
            StopAllCoroutines();
            StartCoroutine(Drive());
        }

        IEnumerator Drive()
        {
            transform.SetPositionAndRotation(start.position, start.rotation);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                transform.SetPositionAndRotation(
                    Vector3.Lerp(start.position, end.position, k),
                    Quaternion.Slerp(start.rotation, end.rotation, k));
                yield return null;
            }
            transform.SetPositionAndRotation(end.position, end.rotation);
        }
    }
}
