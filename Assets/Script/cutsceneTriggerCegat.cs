using MenakSopal.Cutscenes;
using UnityEngine;

public class cutsceneTriggerCegat : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (NPCInteractionSystem.Instance.HasGameFlag("mbok_randa_angry"))
        {
            Destroy(this);
        }
    }

    // Update is called once per frame
    void Update()
    {

    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            if (!NPCInteractionSystem.Instance.HasGameFlag("facing_mbok_randa_active")){
                return;
            }
        
            CutsceneController.Instance.PlayCutscene("cegatMC");
            Destroy(this);
            
        }
    }
}
