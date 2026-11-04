using UnityEngine;

public class disableMtHldr : MonoBehaviour
{
    void Start()
    {
        if (NPCInteractionSystem.Instance.HasGameFlag("arrived_desa_krandon"))
        {
            Destroy(this);
        }
    }

    // Update is called once per frame
    void Update()
    {

    }

}
