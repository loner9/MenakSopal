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
        
            EnsureAmbushNPCsPositioned();
            CutsceneController.Instance.PlayCutscene("cegatMC");
            Destroy(this);
            
        }
    }

    private void EnsureAmbushNPCsPositioned()
    {
        if (NPCManager.Instance == null) return;

        GameObject mrCegatTarget = NPCScheduleData.FindObjectByTagAndName("NPCTarget", "mr_cegat");
        NPC mbokRanda = NPCManager.Instance.GetNPCByID("mbok_randa");

        if (mbokRanda == null || (mrCegatTarget != null && Vector2.Distance(mbokRanda.transform.position, mrCegatTarget.transform.position) > 5f))
        {
            NPCManager.Instance.DespawnNPC("mbok_randa");
            NPCManager.Instance.SpawnNPCAtCurrentScheduledLocation("mbok_randa");
        }

        string[] guardIDs = new[] { "pengawal1", "pengawal2" };
        foreach (string guardID in guardIDs)
        {
            if (NPCManager.Instance.GetNPCByID(guardID) == null)
            {
                NPCManager.Instance.SpawnNPCAtCurrentScheduledLocation(guardID);
            }
        }
    }
}
