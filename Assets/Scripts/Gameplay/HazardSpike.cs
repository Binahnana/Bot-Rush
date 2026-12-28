using UnityEngine;

namespace Phosphor94
{
    public class HazardSpike : MonoBehaviour
    {
        private void OnTriggerEnter2D(Collider2D other)
        {
            TryKillPlayer(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryKillPlayer(other);
        }

        private static void TryKillPlayer(Collider2D other)
        {
            if (other.GetComponent<RetroPlayerController>() != null)
            {
                GameManager.Instance?.OnPlayerDeath();
            }
        }
    }
}
