using UnityEngine;

namespace Phosphor94
{
    /// <summary>
    /// Dual-layer low-contrast dark green parallax terminal grid and hex/assembly code columns.
    /// Moves smoothly with GameCamera without competing against foreground gameplay silhouettes.
    /// </summary>
    public class CodeParallaxBackground : MonoBehaviour
    {
        [SerializeField] private Camera _gameCamera;
        [SerializeField] private Texture2D _gridTexture;
        [SerializeField] private Texture2D _codeTexture;
        [SerializeField] private Material _tiledBaseMaterial;

        private MeshRenderer _gridRenderer;
        private MeshRenderer _codeRenderer;
        private Material _gridMat;
        private Material _codeMat;
        private SectorTheme _currentTheme = SectorTheme.PhosphorGreen;

        private const float GridParallax = 0.15f;
        private const float CodeParallax = 0.35f;

        private void Awake()
        {
            if (_gameCamera == null)
                _gameCamera = Camera.main;

            BuildLayer("Bg_GridLayer", _gridTexture, -50, new Vector2(40f, 24f), 4f, RetroPalette.WithAlpha(RetroPalette.BgCodeMid, 0.24f), out _gridRenderer, out _gridMat);
            BuildLayer("Bg_CodeLayer", _codeTexture, -40, new Vector2(40f, 24f), 8f, RetroPalette.WithAlpha(RetroPalette.BgCodeMid, 0.34f), out _codeRenderer, out _codeMat);
            ApplyTheme(_currentTheme);
        }

        public void ApplyTheme(SectorTheme theme)
        {
            _currentTheme = theme;
            Color mid;
            switch (theme)
            {
                case SectorTheme.AmberTerminal:
                    mid = RetroPalette.BgAmberMid;
                    break;
                case SectorTheme.CrimsonAlert:
                    mid = RetroPalette.BgCrimsonMid;
                    break;
                default:
                    mid = RetroPalette.BgCodeMid;
                    break;
            }

            if (_gridMat != null)
                _gridMat.color = RetroPalette.WithAlpha(mid, 0.24f);
            if (_codeMat != null)
                _codeMat.color = RetroPalette.WithAlpha(mid, 0.34f);
        }

        private void OnDestroy()
        {
            if (_gridMat != null) Destroy(_gridMat);
            if (_codeMat != null) Destroy(_codeMat);
        }

        private void BuildLayer(
            string name,
            Texture2D tex,
            int sortingOrder,
            Vector2 size,
            float tileWorldUnits,
            Color tint,
            out MeshRenderer mr,
            out Material mat)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.SetParent(transform, false);
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);

            var col = quad.GetComponent<Collider>();
            if (col != null) Destroy(col);

            mr = quad.GetComponent<MeshRenderer>();
            mr.sortingOrder = sortingOrder;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            if (_tiledBaseMaterial != null)
            {
                mat = new Material(_tiledBaseMaterial);
            }
            else
            {
                Shader shader = Shader.Find("Phosphor94/TiledUnlit");
                if (shader == null) shader = Shader.Find("Unlit/Transparent");
                mat = new Material(shader);
            }
            mat.color = tint;

            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Point;
                mat.mainTexture = tex;
                mat.mainTextureScale = new Vector2(size.x / tileWorldUnits, size.y / tileWorldUnits);
            }
            mr.material = mat;
        }

        private void LateUpdate()
        {
            if (_gameCamera == null)
            {
                if (RetroCameraRig.Instance != null)
                    _gameCamera = RetroCameraRig.Instance.GetComponent<Camera>();
                if (_gameCamera == null) return;
            }

            Vector3 cp = _gameCamera.transform.position;

            if (_gridRenderer != null && _gridMat != null)
            {
                _gridRenderer.transform.position = new Vector3(cp.x, cp.y, 10f);
                _gridMat.mainTextureOffset = new Vector2(cp.x * GridParallax / 4f, cp.y * GridParallax / 4f);
            }

            if (_codeRenderer != null && _codeMat != null)
            {
                _codeRenderer.transform.position = new Vector3(cp.x, cp.y, 8f);
                _codeMat.mainTextureOffset = new Vector2(cp.x * CodeParallax / 8f, cp.y * CodeParallax / 8f + Time.time * 0.012f);
            }
        }
    }
}
