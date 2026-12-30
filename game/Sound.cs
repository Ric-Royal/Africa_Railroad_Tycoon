using Godot;
using System;
using static System.Math;

public partial class Main
{
    AudioStreamPlayer score,click,ambient;
    AudioStreamWav[] cues;
    string currentBed="";
    const int Hz=22050;
    static AudioStreamWav Wave(double duration, Func<double,double> sample, bool loop=false){
        int n=(int)(duration*Hz);var data=new byte[n*2];
        for(int i=0;i<n;i++){
            double t=(double)i/Hz;
            short v=(short)(Clamp(sample(t)*Min(1,Min(i,n-i)/128d),-1,1)*32760);
            data[i*2]=(byte)(v&255);data[i*2+1]=(byte)(v>>8);
        }
        return new AudioStreamWav{Format=AudioStreamWav.FormatEnum.Format16Bits,MixRate=Hz,Stereo=false,Data=data,LoopMode=loop?AudioStreamWav.LoopModeEnum.Forward:AudioStreamWav.LoopModeEnum.Disabled,LoopBegin=0,LoopEnd=n};
    }
    static double S(double t,double freq)=>Sin(t*Tau*freq);
    static double ToneNote(double t,int key){
        double f=220*Pow(2,(key-57)/12d);
        return (S(t,f)+.38*S(t,2*f)+.12*S(t,3.01*f))*Exp(-4.2*t)*Min(1,t*110);
    }
    void InitSound(){
        score=new AudioStreamPlayer{VolumeDb=-16};ambient=new AudioStreamPlayer{VolumeDb=-15};click=new AudioStreamPlayer{VolumeDb=-11};
        AddChild(score);AddChild(click);AddChild(ambient);
        cues=new[]{
            Wave(.27,t=>.5*ToneNote(t,49)),
            Wave(.075,t=>.25*S(t,690)*Exp(-70*t)),
            Wave(.95,t=>(S(t,277)+S(t,330)+S(t,415))*.22*Sin(PI*t/.95)),
            Wave(.63,t=>.2*ToneNote(t,62)+(t>.09?.21*ToneNote(t-.09,69):0))
        };
        int[] chords={38,43,41,36,38,41,36,43};
        int[] notes={62,69,65,72,69,65,74,69, 67,62,69,74,72,69,67,62, 65,72,69,77,72,69,65,64, 60,67,64,72,67,74,67,64};
        score.Stream=Wave(32,t=>{
            int beat=(int)(t*4),bar=(int)t/2;
            int bass=chords[bar%8];
            double local=t%2;
            double v=(ToneNote(local,bass)+.3*ToneNote(local,bass+7))*.41;
            if(local>1.45)v+=ToneNote(local-1.45,bass+12)*.125;
            for(int i=0;i<4&&i<=beat;i++){
                int step=beat-i;
                if(step%8==4||step%8==7||step%13==0)continue;
                v+=ToneNote(t-.25*step,notes[(step+(bar>=8?3:0))%notes.Length])*(step%4==0?.21:.11);
            }
            return v;
        },true);
    }
    void Chime(int i){if(!sound||auditing)return;click.Stream=cues[i+1];click.Play();}
    void TickAudio(){
        if(auditing)return;
        if(musicOn&&!score.Playing)score.Play();
        if(!musicOn&&score.Playing)score.Stop();
        if(journey==null||!sound||rate==0||freeze){if(ambient.Playing)ambient.Stop();return;}
        if(link.Mode!=currentBed){
            currentBed=link.Mode;
            var random=new Random(782);double mix=0;
            ambient.Stream=Wave(4,t=>{
                mix=.86*mix+(random.NextDouble()-.5)*.14;
                double pulse=Exp(-55*(t%.5))+Exp(-64*((t+.13)%.5));
                return currentBed switch{
                    "Rail"=>.16*S(t,86)+.08*S(t,131)+mix+.45*pulse*(S(t,162)+mix),
                    "Sea"=>mix*(1+.7*Sin(t*PI))+.15*S(t,57),
                    "Air"=>mix+.17*S(t,118)+.05*S(t,612),
                    _=>mix+.16*S(t,66)+.08*S(t,99)
                };
            },true);
        }
        if(!ambient.Playing)ambient.Play();
    }
}
