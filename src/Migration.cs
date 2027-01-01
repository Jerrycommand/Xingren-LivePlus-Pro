// Only known, unedited factory presets are upgraded. User-edited mixes stay byte-compatible.
internal sealed partial class Studio {
    static readonly float[][] PreviewModes={
        new float[]{1,1.04f,-2.3f,1.85f,2.95f,1.18f,.52f,1,.82f,1.02f,.97f,1.06f,1.28f,-4,1,0},
        new float[]{1,1.72f,.2f,3.4f,4.2f,1.55f,1.05f,1,.58f,.98f,.86f,.95f,1.7f,-6,1,0},
        new float[]{1,.58f,-3.65f,-.15f,2.4f,.55f,.8f,1,.55f,1,1,1,1.4f,-4.5f,1,0},
        new float[]{1,1.18f,-1.5f,2.1f,3.7f,1.15f,1,1,1.35f,1.08f,1.45f,1.38f,1.2f,-5,1,0},
        new float[]{1,1.2f,-1,1.8f,3.4f,1.1f,.88f,0,0,1,1,1,1.38f,-4,1,0},
        new float[]{1,1.1f,-1.9f,2.1f,3.6f,1.2f,.95f,1,.75f,1,1,1,1.4f,-4.5f,1,0}
    };
    internal static Mix Migrate(Mix current,Mix personal){
        if(current==null)return null;
        for(int i=0;i<8;i++){
            Mix original;
            if(i<6){
                original=new Mix{p=(float[])PreviewModes[i].Clone()};
                if(i==4)original.Select(0);
                if(i==5)original.ai=new float[4];
                if(i==1){original.ai[0]=.68f;original.ai[1]=1.2f;}
                if(i==2)original.ai[0]=1.22f;
                if(i==3)original.ai[2]=.72f;
            }else{
                if(personal==null)break;
                original=personal.Copy();original.ai=new float[4];
                if(i==6){
                    original.ai=new float[]{.72f,1.30f,1.35f,0};
                    original.p[14]=1;original.Put(13,original.p[13]-1.6f);
                }
            }
            if(Same(original,current)){
                var result=i<6?Mix.Preset(i):BlendPersonal(personal,i==6);
                result.p[0]=current.p[0];return result;
            }
        }
        return current;
    }
}
