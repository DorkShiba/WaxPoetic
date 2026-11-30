using Systems;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    // 오프닝 씬의 배경 이미지. 대사의 imageNum에 맞춰 스프라이트를 바꾼다.
    // 오프닝 씬의 Image 오브젝트에 붙이고, sprites에 opening-1부터 순서대로 넣는다. (imageNum 1 -> sprites[0])
    [RequireComponent(typeof(Image))]
    public class CutScene : MonoBehaviour
    {
        [SerializeField] private Sprite[] sprites;

        private SpriteRenderer _image;

        private void Awake()
        {
            _image = GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            DialogueManager dialogue = Managers.Dialogue;
            if (dialogue == null)
                return;

            dialogue.OnLineChanged -= HandleLineChanged;
            dialogue.OnLineChanged += HandleLineChanged;
        }

        private void OnDisable()
        {
            DialogueManager dialogue = Managers.Dialogue;
            if (dialogue == null)
                return;

            dialogue.OnLineChanged -= HandleLineChanged;
        }

        private void HandleLineChanged(DialogueLine line)
        {
            // 이미지가 없는 줄이면 이전 이미지를 그대로 둔다
            if (line.imageNum < 1)
                return;

            int index = line.imageNum - 1;
            if (sprites == null || index >= sprites.Length || sprites[index] == null)
            {
                Debug.LogWarning($"[OpeningImageUI] imageNum {line.imageNum}에 해당하는 스프라이트가 없습니다.", this);
                return;
            }

            _image.sprite = sprites[index];
        }
    }
}
