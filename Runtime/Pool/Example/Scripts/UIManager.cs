using System.Collections.Generic;
using UnityEngine;
namespace Example.Pool {
    public class UIManager:MonoBehaviour {
        [SerializeField] private ThumbnailInfoPrefab thumbnailInfoPrefab;
        [SerializeField] private RectTransform content;
        [SerializeField] private int poolSize = 10;
        private const string GROUP = "UI_THUMBNAILS";
        private void Start() {
            GeneratePrefabs();
        }
        [ContextMenu("Generate Prefabs")]
        private void GeneratePrefabs() {
            List<ThumbnailInfoPrefab> createdThumbnailsList = FastPoolManager.Instance.SpawnBatch(thumbnailInfoPrefab,content,GROUP,poolSize);

            for (int i = 0;i < createdThumbnailsList.Count;i++) {
                ThumbnailInfoPrefab createdThumbnail = createdThumbnailsList[i];
                createdThumbnail.gameObject.name = $"Object_{i}";
                createdThumbnail.AssignThumbnailNumber(i);
            }
        }
    }//UIManager class end
}
