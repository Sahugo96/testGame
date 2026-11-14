using UnityEngine;

namespace Game.Client.World
{
    /// <summary>
    /// Character portrait for the character window: a small stage far below the world on its own layer, filmed by a
    /// camera into a texture. The camera renders only while the window is open.
    /// </summary>
    public sealed class CharacterPreview : MonoBehaviour
    {
        private static readonly Vector3 StagePosition = new Vector3(0f, -500f, 0f);
        private static readonly Vector3 CameraOffset = new Vector3(0f, 1.1f, 3.6f);
        private static readonly Color Background = new Color(0.12f, 0.11f, 0.1f, 1f);
        private const float CameraFieldOfView = 40f;
        private const float RotationDegreesPerSecond = 25f;
        private const float FullTurnDegrees = 360f;
        private const int TextureSize = 512;
        private const int DepthBits = 16;

        private Camera _camera;
        private Transform _model;
        private float _turn;

        public RenderTexture Texture { get; private set; }

        public static CharacterPreview Create()
        {
            var go = new GameObject("CharacterPreview");
            CharacterPreview preview = go.AddComponent<CharacterPreview>();
            preview.Build();
            return preview;
        }

        public void SetVisible(bool visible) => _camera.enabled = visible;

        /// <summary>Shows a figure (the character dressed as in the world) in place of the previous one.</summary>
        public void Show(Figure figure)
        {
            if (_model != null)
            {
                _model.gameObject.SetActive(false);
                Destroy(_model.gameObject);
            }
            _model = figure.Model;
            _model.SetParent(transform, false);
            _model.localRotation = Quaternion.Euler(0f, _turn, 0f);
            foreach (Transform part in _model.GetComponentsInChildren<Transform>())
            {
                part.gameObject.layer = RenderLayers.Preview;
            }
        }

        private void Build()
        {
            transform.position = StagePosition;
            Texture = new RenderTexture(TextureSize, TextureSize, DepthBits);
            var cameraObject = new GameObject("PreviewCamera");
            cameraObject.transform.SetParent(transform, false);
            cameraObject.transform.localPosition = CameraOffset;
            cameraObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            _camera = cameraObject.AddComponent<Camera>();
            _camera.cullingMask = RenderLayers.PreviewMask;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Background;
            _camera.fieldOfView = CameraFieldOfView;
            _camera.targetTexture = Texture;
            _camera.enabled = false;
        }

        private void Update()
        {
            if (_camera.enabled && _model != null)
            {
                _turn = Mathf.Repeat(_turn + RotationDegreesPerSecond * Time.deltaTime, FullTurnDegrees);
                _model.localRotation = Quaternion.Euler(0f, _turn, 0f);
            }
        }

        private void OnDestroy()
        {
            if (Texture != null)
            {
                Texture.Release();
                Destroy(Texture);
            }
        }
    }
}
