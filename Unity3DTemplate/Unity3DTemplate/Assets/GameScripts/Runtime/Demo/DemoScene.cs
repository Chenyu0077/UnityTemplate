using System.Collections.Generic;
using GameScripts.Modules.Input;
using GameScripts.UI;
using UnityEngine;
using ZEngine.Manager.UI;

namespace GameScripts.Demo
{
    /// <summary>
    /// 3D 示例场景：程序化生成地面与立方体阵列，演示透视相机平移/缩放、射线拾取和 FairyGUI 面板接入。
    /// <para>不依赖任何业务美术资源；换成正式内容时，把 <see cref="BuildScene"/> 替换为真实关卡生成，
    /// 保留相机、输入与面板调用即可。</para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DemoScene : MonoBehaviour
    {
        [Header("网格")]
        [SerializeField, Min(2)] private int gridSize = 12;
        [SerializeField, Min(0.5f)] private float spacing = 1.2f;

        [Header("相机")]
        [SerializeField] private float panSpeed = 14f;
        [SerializeField] private float zoomSpeed = 0.08f;
        [SerializeField] private Vector2 heightRange = new Vector2(6f, 26f);

        private Camera _camera;
        private Transform _selected;
        private Material _cellMaterial;
        private Material _selectedMaterial;

        private void Start()
        {
            _camera = Camera.main;
            if (_camera == null)
            {
                var cameraObject = new GameObject("Demo Camera", typeof(Camera), typeof(AudioListener));
                cameraObject.tag = "MainCamera";
                _camera = cameraObject.GetComponent<Camera>();
                _camera.transform.SetPositionAndRotation(
                    new Vector3(0f, 14f, -14f), Quaternion.Euler(45f, 0f, 0f));
            }

            _camera.orthographic = false;
            BuildScene();
        }

        private void Update()
        {
            GameInput input = GameInput.Current;
            if (input == null) return;

            // 相机：WASD 沿地面平移，滚轮沿视线前后移动；保持模板的输入契约。
            CameraInput cameraInput = input.ReadCamera();
            Vector3 forward = Vector3.ProjectOnPlane(_camera.transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(_camera.transform.right, Vector3.up).normalized;
            float dt = Time.unscaledDeltaTime;
            _camera.transform.position += (right * cameraInput.Pan.X + forward * cameraInput.Pan.Y) * panSpeed * dt;
            Vector3 zoomed = _camera.transform.position + _camera.transform.forward * cameraInput.Zoom * zoomSpeed;
            zoomed.y = Mathf.Clamp(zoomed.y, heightRange.x, heightRange.y);
            _camera.transform.position = zoomed;

            // 拾取：UI 遮挡时不穿透；命中立方体后打开模板面板展示 Luban 示例数据。
            if (!input.ConsumePress(InputActionId.Select) || input.PointerBlocked) return;
            InputVector pointer = input.PointerScreen;
            Ray ray = _camera.ScreenPointToRay(new Vector3(pointer.X, pointer.Y, 0f));
            if (!Physics.Raycast(ray, out RaycastHit hit, 500f)) return;

            Transform cell = hit.collider != null ? hit.collider.transform : null;
            if (cell == null || cell.parent != transform) return;
            Select(cell);
            OpenPanel(cell.name, hit.point);
        }

        private void OnGUI()
        {
            GUI.Label(new Rect(16f, 16f, 720f, 48f),
                "3D 模板示例 · WASD 平移 · 滚轮缩放 · 左键立方体打开模板面板");
        }

        private void BuildScene()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            _cellMaterial = new Material(lit) { color = new Color(0.28f, 0.34f, 0.44f) };
            _selectedMaterial = new Material(lit) { color = new Color(0.35f, 0.62f, 0.95f) };

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(transform, false);
            ground.transform.localScale = Vector3.one * (gridSize * spacing * 0.12f);
            ground.GetComponent<Renderer>().sharedMaterial =
                new Material(lit) { color = new Color(0.14f, 0.16f, 0.20f) };

            float offset = (gridSize - 1) * 0.5f * spacing;
            for (int z = 0; z < gridSize; z++)
            {
                for (int x = 0; x < gridSize; x++)
                {
                    var cell = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cell.name = $"Cell {x},{z}";
                    cell.transform.SetParent(transform, false);
                    float height = 0.4f + ((x * 7 + z * 13) % 5) * 0.18f;
                    cell.transform.localPosition = new Vector3(
                        x * spacing - offset, height * 0.5f, z * spacing - offset);
                    cell.transform.localScale = new Vector3(spacing * 0.8f, height, spacing * 0.8f);
                    cell.GetComponent<Renderer>().sharedMaterial = _cellMaterial;
                }
            }

            GameScripts.Core.GameLog.Info($"[Demo] 已生成 {gridSize * gridSize} 个 3D 格子。");
        }

        private void Select(Transform cell)
        {
            if (_selected != null && _selected != cell)
                _selected.GetComponent<Renderer>().sharedMaterial = _cellMaterial;

            _selected = cell;
            _selected.GetComponent<Renderer>().sharedMaterial = _selectedMaterial;
        }

        private void OpenPanel(string cellName, Vector3 point)
        {
            var items = new List<TemplateItemData>
            {
                new TemplateItemData(cellName, $"命中点 ({point.x:F1}, {point.y:F1}, {point.z:F1})")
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
