using TMPro;
using UnityEngine;
namespace Example.Pool {
    public class ThumbnailInfoPrefab:MonoBehaviour,IPoolable {
        [SerializeField] private TextMeshProUGUI numberText;
        public void OnSpawn() {
            Debug.Log($"{gameObject.name} spawned!");
        }
        public void OnDespawn() {
            Debug.Log($"{gameObject.name} despawned!");
        }
        internal void AssignThumbnailNumber(int number) {
            numberText.text = number.ToString("00");
        }
    }//ThumbnailInfoPrefab class end
}