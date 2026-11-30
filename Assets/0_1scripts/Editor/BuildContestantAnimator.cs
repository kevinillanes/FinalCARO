using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class BuildContestantAnimator
{
    public static void Create()
    {
        const string path="Assets/Resources/Contestant.controller";
        if(AssetDatabase.LoadAssetAtPath<AnimatorController>(path)!=null)return;
        var controller=AnimatorController.CreateAnimatorControllerAtPath(path);
        foreach(string motion in new[]{"Idle","Walk","Run","Jump","Push","Attack","Hurt","Death","Interact","Pull"}){
            var clip=new AnimationClip{name=motion,frameRate=24};
            float duration=motion=="Idle"?.85f:motion=="Walk"?.65f:motion=="Death"?.65f:.38f;
            clip.SetCurve("",typeof(ContestantAnimator),"phase",AnimationCurve.Linear(0,0,duration,1));
            var settings=AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime=motion=="Idle" || motion=="Walk" || motion=="Run";
            AnimationUtility.SetAnimationClipSettings(clip,settings);
            AssetDatabase.AddObjectToAsset(clip,controller);
            controller.AddMotion(clip);
        }
        AssetDatabase.SaveAssets();
    }
}
