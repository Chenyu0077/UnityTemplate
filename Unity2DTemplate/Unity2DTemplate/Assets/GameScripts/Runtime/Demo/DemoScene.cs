using System.Collections.Generic;
using GameScripts.Modules.Input;
using GameScripts.UI;
using UnityEngine;
using ZEngine.Manager.UI;

namespace GameScripts.Demo
{
    /// <summary>
    /// 2D 示例场景：程序化生成棋盘格，演示相机平移/缩放、点击拾取和 FairyGUI 面板接入。
    /// <para>不依赖任何业务美术资源；换成正式内容时，把 <see cref="BuildGrid"/> 替换为
    /// 真实的地图/精灵生成，保留输入与面板调用即可。</para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DemoScene : MonoBehaviour
    {
        [Header("网格")]
        [SerializeField, Min(2)] private int gridSize = 24;
        [SerializeField, Min(0.1f)] private float cellSize = 1f;

        [Header("相机")]
        [SerializeField] private float panSpeed = 12f;
        [SerializeField] private float zoomSpeed = 0.6f;
        [SerializeField] private Vector2 zoomRange = new Vector2(2f, 20f);

        private Camera _camera;
        private readonly List<SpriteRenderer> _cells = new List<SpriteRenderer>(1024);
        private SpriteRenderer _selected;

        private void Start()
        {
            _camera = Camera.main;
            if (_camera == null)
            {
                var cameraObject = new GameObject("Demo Camera", typeof(Camera), typeof(AudioListener));
                cameraObject.tag = "MainCamera";
                _camera = cameraObject.GetComponent<Camera>();
                _camera.orthographic = true;
                _camera.orthographicSize = 8f;
                _camera.transform.position = new Vector3(0f, 0f, -10f);
            }

            _camera.orthographic = true;
            BuildGrid();
        }

        private void Update()
        {
            GameInput input = GameInput.Current;
            if (input == null) return;

            // 相机：WASD/左摇杆平移，滚轮缩放；与业务相机系统使用同一套输入契约。
            CameraInput cameraInput = input.ReadCamera();
            float dt = Time.unscaledDeltaTime;
            _camera.transform.position += new Vector3(
                cameraInput.Pan.X * panSpeed * dt,
                cameraInput.Pan.Y * panSpeed * dt,
                0f);
            _camera.orthographicSize = Mathf.Clamp(
                _camera.orthographicSize - cameraInput.Zoom * zoomSpeed,
                zoomRange.x, zoomRange.y);

            // 拾取：UI 遮挡时不穿透；点击格子后打开模板面板展示 Luban 示例数据。
            if (!input.ConsumePress(InputActionId.Select) || input.PointerBlocked) return;
            InputVector pointer = input.PointerScreen;
            Vector3 world = _camera.ScreenToWorldPoint(new Vector3(pointer.X, pointer.Y, -_camera.transform.position.z));
            if (TryCell(world, out Vector2Int cell, out SpriteRenderer renderer))
            {
                Select(renderer);
                OpenPanel(cell);
            }
        }

        private void OnGUI()
        {
            GUI.Label(new Rect(16f, 16f, 720f, 48f),
                "2D 模板示例 · WASD 平移 · 滚轮缩放 · 左键格子打开模板面板");
        }

        private void BuildGrid()
        {
            // 运行时生成 1×1 白底纹理：不依赖任何美术资源，SpriteRenderer 用 color 上色。
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();

            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f), 1f);

            float offset = (gridSize - 1) * 0.5f * cellSize;
            for (int y = 0; y < gridSize; y++)
            {
                for (int x = 0; x < gridSize; x++)
                {
                    var cellObject = new GameObject($"Cell {x},{y}");
                    cellObject.transform.SetParent(transform, false);
                    cellObject.transform.position = new Vector3(
                        x * cellSize - offset, y * cellSize - offset, 0f);
                    cellObject.transform.localScale = Vector3.one * (cellSize * 0.94f);

                    var renderer = cellObject.AddComponent<SpriteRenderer>();
                    renderer.sprite = sprite;
                    renderer.color = ColorFor(x, y);
                    renderer.sortingOrder = 0;
                    _cells.Add(renderer);
                }
            }

            GameScripts.Core.GameLog.Info($"[Demo] 已生成 {_cells.Count} 个格子。");
        }

        private static Color ColorFor(int x, int y)
        {
            bool even = (x + y) % 2 == 0;
            return even
                ? new Color(0.20f, 0.24f, 0.31f)
                : new Color(0.27f, 0.32f, 0.40f);
        }

        private bool TryCell(Vector3 world, out Vector2Int cell, out SpriteRenderer renderer)
        {
            cell = default;
            renderer = null;
            float offset = (gridSize - 1) * 0.5f * cellSize;
            int x = Mathf.RoundToInt((world.x + offset) / cellSize);
            int y = Mathf.RoundToInt((world.y + offset) / cellSize);
            if (x < 0 || y < 0 || x >= gridSize || y >= gridSize) return false;

            cell = new Vector2Int(x, y);
            renderer = _cells[y * gridSize + x];
            return true;
        }

        private void Select(SpriteRenderer renderer)
        {
            if (_selected != null && _selected != renderer)
                _selected.color = ColorFor(
                    Mathf.RoundToInt(_selected.transform.position.x / cellSize + (gridSize - 1) * 0.5f),
                    Mathf.RoundToInt(_selected.transform.position.y / cellSize + (gridSize - 1) * 0.5f));

            _selected = renderer;
            _selected.color = new Color(0.30f, 0.55f, 0.85f);
        }

        private void OpenPanel(Vector2Int cell)
        {
            var items = new List<TemplateItemData>
            {
                new TemplateItemData($"格子 ({cell.x}, {cell.y})", "点击格子后由业务代码打开 FGUI 面板。")
            };

            var launcher = GameScripts.Core.GameLauncher.Instance;
            if (launcher?.Modules != null && launcher.Modules.TryGet(out DemoModule demo))
            {
                foreach (var row in demo.Items)
                    items.Add(new TemplateItemData($"#{row.Id} {row.Name} ×{row.Count}", row.Desc));
            }

            var ui = UIManager.Instance;
            var opened = ui.GetView<TemplateView>();
            if (opened != null) ui.CloseView(opened.ID);
            TemplateDemo.Open(items);
        }
    }
}
