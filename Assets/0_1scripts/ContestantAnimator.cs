using UnityEngine;

[RequireComponent(typeof(Animator),typeof(CapsuleCollider))]
public sealed class ContestantAnimator : MonoBehaviour
{
    // Authored by the phase curves in the contestant AnimatorController.
    public float phase;
    private Animator animatorComponent;
    private int playing;

    private void Awake()
    {
        animatorComponent=GetComponent<Animator>();
        animatorComponent.runtimeAnimatorController=Resources.Load<RuntimeAnimatorController>("Contestant");
        animatorComponent.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        var body=GetComponent<CapsuleCollider>();
        body.center=new Vector3(0,.95f,0);
        body.height=1.9f;
        body.radius=.40f;
        body.isTrigger=true;
    }

    internal float Sample(CastMotion motion,float speed)
    {
        int state=Animator.StringToHash("Base Layer."+motion);
        if(playing!=state){animatorComponent.Play(state,0,0);playing=state;}
        animatorComponent.speed=speed;
        return phase;
    }
}
