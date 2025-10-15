using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static JellyColorRandomizer;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("UI References")]
    public GameObject levelTargetPanel;
    public Image[] targetColorIcons;
    [SerializeField] private GameObject[] targetCountLabels;

    [Header("References")]
    [SerializeField] private GameObject colorLibraryObject;
    private JellyColorRandomizer colorLibrary;


    public GameObject winPanel;
    public GameObject losePanel;
    public Button nextButton;
    public Button retryButton;

    public Button retryButton2;

    [Header("Level Settings")]
    public string mapsFolder = "Maps"; // relative to Resources or Assets/
    private TextAsset[] mapFiles;
    private int currentLevel = 0;
    private bool gameEnded = false;

    private readonly Dictionary<JellyColorType, int> targetCounts = new();
    private readonly List<JellyColorType> targetColors = new();

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        // DontDestroyOnLoad(gameObject);

        if (colorLibraryObject != null)
            colorLibrary = colorLibraryObject.GetComponent<JellyColorRandomizer>();
    }

    void Start()
    {
        LoadAllMaps();

        // 🔹 Lấy level hiện tại từ profile (mặc định 0 nếu chưa có)
        currentLevel = PlayerPrefs.GetInt("CurrentLevel", 0);
        LoadLevel(currentLevel);

        // Gắn nút
        nextButton.onClick.AddListener(NextLevel);
        retryButton.onClick.AddListener(RetryLevel);
        retryButton2.onClick.AddListener(RetryLevel);
    }

    // =====================================================
    // === LOAD ALL MAPS ===================================
    // =====================================================
    private void LoadAllMaps()
    {
        // Load toàn bộ file trong folder "Maps" (Assets/Maps)
#if UNITY_EDITOR
        string path = Path.Combine(Application.dataPath, mapsFolder);
        var txtFiles = Directory.GetFiles(path, "MapLevel_*.txt");
        mapFiles = txtFiles
            .Select(f =>
            {
                string relPath = "Assets" + f.Replace(Application.dataPath, "").Replace("\\", "/");
                return UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(relPath);
            })
            .Where(t => t != null)
            .OrderBy(t => ExtractLevelNumber(t.name))
            .ToArray();
#else
        // Nếu build, load qua Resources (nếu Maps nằm trong Assets/Resources)
        mapFiles = Resources.LoadAll<TextAsset>(mapsFolder)
            .OrderBy(t => ExtractLevelNumber(t.name))
            .ToArray();
#endif

        Debug.Log($"[GameManager] Found {mapFiles.Length} level maps.");
    }

    private int ExtractLevelNumber(string name)
    {
        // Ví dụ: MapLevel_03 → 3
        var parts = name.Split('_');
        if (parts.Length > 1 && int.TryParse(parts[^1], out int num))
            return num;
        return 0;
    }

    // =====================================================
    // === LOAD LEVEL ======================================
    // =====================================================
    public void LoadLevel(int index)
    {
        if (mapFiles == null || mapFiles.Length == 0)
        {
            Debug.LogError("[GameManager] ❌ Không có file map nào!");
            return;
        }

        gameEnded = false;
        winPanel.SetActive(false);
        losePanel.SetActive(false);

        currentLevel = index % mapFiles.Length;
        var map = mapFiles[currentLevel];

        Debug.Log($"[GameManager] 🔄 Load Level {currentLevel + 1}: {map.name}");

        var spawner = FindObjectOfType<GraphGridSpawner>();
        if (spawner != null)
        {
            spawner.mapText = map;
            spawner.InitializeAndGenerate();
        }
    }

    public void NextLevel()
    {
        if (!gameEnded) return;

        // Sang level kế tiếp, nếu vượt thì quay về đầu
        currentLevel = (currentLevel + 1) % mapFiles.Length;

        // ✅ Lưu level vào profile người chơi
        PlayerPrefs.SetInt("CurrentLevel", currentLevel);
        PlayerPrefs.Save();

        // ✅ Reload scene để load map mới
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void RetryLevel()
    {
        // if (gameEnded)
        //     LoadLevel(currentLevel);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }


    // =====================================================
    // === TARGET SETUP ====================================
    // =====================================================
    public void SetupTargets(List<int> targetList)
    {
        targetColors.Clear();
        targetCounts.Clear();

        List<JellyColorRandomizer.JellyMaterial> materials = null;

        // ✅ Lấy danh sách màu từ prefab được gán sẵn
        if (colorLibrary != null && colorLibrary.materialSet != null && colorLibrary.materialSet.Length > 0)
            materials = colorLibrary.materialSet.ToList();

        if (materials == null || materials.Count == 0)
        {
            Debug.LogWarning("[GameManager] ⚠️ colorLibrary trống, dùng fallback random.");
            var allTypes = System.Enum.GetValues(typeof(JellyColorRandomizer.JellyColorType));
            for (int i = 0; i < targetList.Count && i < 3; i++)
            {
                var type = (JellyColorRandomizer.JellyColorType)allTypes.GetValue(Random.Range(0, allTypes.Length));
                targetColors.Add(type);
                targetCounts[type] = targetList[i];
            }
        }
        else
        {
            ShuffleList(materials);

            int count = Mathf.Min(targetList.Count, 3, materials.Count);
            for (int i = 0; i < count; i++)
            {
                var type = materials[i].type;
                targetColors.Add(type);
                targetCounts[type] = targetList[i];
            }
        }

        UpdateTargetUI();
    }


    private void ShuffleList<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }


    private void UpdateTargetUI()
    {
        // Ẩn toàn bộ icon và label trước
        for (int i = 0; i < targetColorIcons.Length; i++)
        {
            if (targetColorIcons[i] != null)
                targetColorIcons[i].gameObject.SetActive(false);

            if (i < targetCountLabels.Length && targetCountLabels[i] != null)
                targetCountLabels[i].gameObject.SetActive(false);
        }

        // Cập nhật theo số lượng mục tiêu thật
        for (int i = 0; i < targetColors.Count && i < targetColorIcons.Length; i++)
        {
            var type = targetColors[i];
            var mat = FindMaterialByType(type);
            var color = mat != null ? mat.color : Color.white;

            // ✅ Lấy component Image và set color
            if (targetColorIcons[i] != null)
            {
                var img = targetColorIcons[i].GetComponent<Image>();
                if (img != null)
                    img.color = color;

                targetColorIcons[i].gameObject.SetActive(true);
            }

            // ✅ Cập nhật số lượng (TMP_Text)
            if (i < targetCountLabels.Length && targetCountLabels[i] != null)
            {
                var tmp = targetCountLabels[i].GetComponent<TMPro.TMP_Text>();
                if (tmp != null && targetCounts.ContainsKey(type))
                    tmp.text = targetCounts[type].ToString();

                targetCountLabels[i].gameObject.SetActive(true);
            }
        }
    }


    private Material FindMaterialByType(JellyColorType type)
{
    // Ưu tiên dùng library prefab được gán sẵn
    if (colorLibrary != null && colorLibrary.materialSet != null)
    {
        foreach (var m in colorLibrary.materialSet)
            if (m.type == type) return m.material;
    }

    // Fallback nếu library không có (hiếm khi)
    var colorizer = FindObjectOfType<JellyColorRandomizer>();
    if (colorizer != null)
    {
        foreach (var m in colorizer.materialSet)
            if (m.type == type) return m.material;
    }

    return null;
}


    // =====================================================
    // === GAME EVENTS =====================================
    // =====================================================
    public void OnGroupEliminated(JellyColorType type, int count)
    {
        if (gameEnded || !targetCounts.ContainsKey(type)) return;

        targetCounts[type] = Mathf.Max(0, targetCounts[type] - count);
        UpdateTargetUI();

        if (IsAllTargetsDone())
            StartCoroutine(HandleWin());
    }

    private bool IsAllTargetsDone()
    {
        foreach (var kv in targetCounts)
            if (kv.Value > 0) return false;
        return true;
    }

    public void HandleLose()
    {
        if (gameEnded) return;
        gameEnded = true;
        losePanel.SetActive(true);
    }

    private IEnumerator HandleWin()
    {
        gameEnded = true;
        yield return new WaitForSeconds(0.5f);
        winPanel.SetActive(true);
    }
    
}
