using UnityEngine;

// Dữ liệu của một map (ScriptableObject): tên, mô tả, ảnh xem trước, prefab và nhạc.
// Mỗi map có một file riêng trong Assets/_Game/Data/Stages.
[CreateAssetMenu(menuName = "SmashFighter/Stage Data")]
public class StageData : ScriptableObject
{
    public string stageName = "New Stage";   // tên hiển thị
    [TextArea] public string description;    // mô tả ngắn
    public Sprite previewImage;              // ảnh xem trước ở màn chọn map
    public GameObject stagePrefab;           // prefab của map
    public AudioClip music;                  // nhạc nền
}
