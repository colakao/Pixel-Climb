namespace Player
{
    using UnityEngine;

    public class PlayerInput : MonoBehaviour
    {
        public static PlayerInput Instance { get; private set; }

        private Camera _mainCamera;
        private PlayerController _player;

        private void Awake()
        {
            if (Instance == null)
                Instance = this;
            else
                Destroy(this);

            _mainCamera = Camera.main;
            _player = PlayerController.Instance;
        }

        /// <summary>Screen points to ignore (e.g. the level test scene's button bar). Null = none.</summary>
        public static System.Func<Vector2, bool> IgnoreScreenPoint;

        private void Update()
        {
            if (_player == null) _player = PlayerController.Instance;
            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_player == null || _mainCamera == null) return;

            if (Input.GetKeyDown(KeyCode.Mouse0) && !(IgnoreScreenPoint?.Invoke(Input.mousePosition) ?? false))
            {
                var _touchPosition = (Vector2)_mainCamera.ScreenToWorldPoint(Input.mousePosition);
                var jumpDirection = _touchPosition - (Vector2)_player.transform.position;

                _player.UpdateJump(jumpDirection);
            }

            foreach (Touch touch in Input.touches)
            {
                if (touch.phase == TouchPhase.Began && !(IgnoreScreenPoint?.Invoke(touch.position) ?? false))
                {
                    var position = _mainCamera.ScreenToWorldPoint(touch.position);
                    var jumpDirection = position - _player.transform.position;

                    _player.UpdateJump(jumpDirection);
                }
            }            
        }
    }
}