using UnityEngine;
using UnityEngine.InputSystem;

namespace ARTreasureHunt.MiniGames.Maze
{
    public class PlayerController : MonoBehaviour
    {
        public int score = 0;
        public bool isBoss;
        public bool ShowGameOver = false, enterBoss = false, gameCompleted = false;
        public float speed = 10f;
        public Rigidbody rb;

        [SerializeField] private int pelletsRequired = 4;

        private MazeGameManager gm;
        private MazeMiniGame _mazeMiniGame;
        private Transform _boardSpace;
        private bool _isPaused;
        private bool _stageTriggered;

        public int PelletsRequired => pelletsRequired;

        public void BindMiniGame(MazeMiniGame miniGame, Transform boardSpace)
        {
            _mazeMiniGame = miniGame;
            _boardSpace = boardSpace;
            _stageTriggered = false;
            ShowGameOver = false;
        }

        public void SetPaused(bool paused)
        {
            _isPaused = paused;
            if (_isPaused && rb != null)
            {
                rb.velocity = Vector3.zero;
            }
        }

        private void Start()
        {
            if (rb == null)
            {
                rb = GetComponent<Rigidbody>();
            }

            if (_mazeMiniGame == null)
            {
                _mazeMiniGame = GetComponentInParent<MazeMiniGame>();
            }

            if (_boardSpace == null)
            {
                _boardSpace = transform.parent;
            }

            if (_mazeMiniGame == null)
            {
                GameObject controllerObj = GameObject.FindWithTag("GameController");
                if (controllerObj != null)
                {
                    gm = controllerObj.GetComponent<MazeGameManager>();
                }
            }
        }

        private void Update()
        {
            if (rb == null)
            {
                return;
            }

            if (_isPaused)
            {
                rb.velocity = Vector3.zero;
                return;
            }

            Vector2 input = ReadMovementInput();
            Vector3 localMove = new Vector3(input.x, 0f, input.y) * speed;
            rb.velocity = _boardSpace != null
                ? _boardSpace.TransformDirection(localMove)
                : localMove;
        }

        private static Vector2 ReadMovementInput()
        {
            Vector2 input = Gamepad.current != null ? Gamepad.current.leftStick.ReadValue() : Vector2.zero;

#if UNITY_EDITOR
            if (input.sqrMagnitude < 0.01f && Keyboard.current != null)
            {
                float x = 0f;
                float y = 0f;
                if (Keyboard.current.leftArrowKey.isPressed) x -= 1f;
                if (Keyboard.current.rightArrowKey.isPressed) x += 1f;
                if (Keyboard.current.downArrowKey.isPressed) y -= 1f;
                if (Keyboard.current.upArrowKey.isPressed) y += 1f;
                input = new Vector2(x, y);
                if (input.sqrMagnitude > 1f)
                {
                    input.Normalize();
                }
            }
#endif
            return input;
        }

        private void OnTriggerEnter(Collider collision)
        {
            if (_isPaused || _stageTriggered)
            {
                return;
            }

            if (collision.CompareTag("Power"))
            {
                collision.gameObject.SetActive(false);
                score += 1;
                _mazeMiniGame?.NotifyScoreChanged(score, pelletsRequired);

                if (score >= pelletsRequired)
                {
                    _stageTriggered = true;
                    if (_mazeMiniGame != null)
                    {
                        _mazeMiniGame.NotifyStageCleared(isBoss);
                    }
                    else if (gm != null)
                    {
                        if (!isBoss) gm.enterBoss();
                        else gm.finishGame();
                    }
                }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_isPaused || _stageTriggered)
            {
                return;
            }

            if (collision.gameObject.CompareTag("Ghost"))
            {
                ShowGameOver = true;
                _mazeMiniGame?.NotifyPlayerCaught();
            }
        }
    }
}
