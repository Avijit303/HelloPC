using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net.Http;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal sealed class Conversation
{
    readonly List<object> history = new List<object>();
    internal void Clear() { history.Clear(); }

    internal async Task<string> Ask(string question, HttpClient client)
    {
        var messages = new List<object> {
            new {role="system", content="You are a conversational desktop assistant. Answer in plain English in up to four short sentences for speech. You cannot control the computer, see the screen or access the internet."}
        };
        messages.AddRange(history);
        var user = new {role="user", content=question};
        messages.Add(user);
        var json = new JavaScriptSerializer();
        var body = json.Serialize(new {model="qwen2.5:1.5b", messages, stream=false, options=new {num_predict=180}});
        using (var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"))
        using (var response = await client.PostAsync("http://127.0.0.1:11434/api/chat",content).ConfigureAwait(false))
        {
            response.EnsureSuccessStatusCode();
            var data=json.Deserialize<Dictionary<string,object>>(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
            string answer=(string)((Dictionary<string,object>)data["message"])["content"];
            if(string.IsNullOrWhiteSpace(answer)) throw new Exception("Empty reply");
            history.Add(user);
            history.Add(new {role="assistant",content=answer});
            if(history.Count>8) history.RemoveRange(0,2);
            return answer;
        }
    }
    internal static HttpClient Connect()
    {
        return new HttpClient(new HttpClientHandler {UseProxy=false,AllowAutoRedirect=false});
    }
}

internal sealed class Assistant : Form
{
    readonly VoiceOrb orb = new VoiceOrb();
    readonly Conversation chat;
    readonly HttpClient client=Conversation.Connect();
    SpeechRecognitionEngine mic;
    SpeechSynthesizer speaker;
    Label state=new Label();
    TextBox input=new TextBox(), output=new TextBox();
    Button talk=new Button(), send=new Button(), reset=new Button();
    CheckBox aloud=new CheckBox(), follow=new CheckBox();
    bool busy, closed;

    internal Assistant(Conversation conversation, bool voice)
    {
        chat=conversation;
        Text="Hello PC   /   Local assistant";
        Font=new Font("Segoe UI",11);
        BackColor=Color.White;
        ClientSize=new Size(550,606);
        StartPosition=FormStartPosition.CenterParent;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=MinimizeBox=false;
        Place(orb,"",0,0,550,181);
        Place(state,"Ask a question or follow up",0,181,550,42);
        state.TextAlign=ContentAlignment.MiddleCenter;
        state.ForeColor=Color.White;
        state.BackColor=VoiceOrb.Night;
        Place(input,"",20,60,410,35);
        input.MaxLength=2000;
        Place(send,"Send",440,56,90,38);
        Place(output,"",20,112,510,200);
        output.Multiline=true;
        output.ReadOnly=true;
        output.ScrollBars=ScrollBars.Vertical;
        output.Height=200;
        output.BackColor=Color.WhiteSmoke;
        Place(aloud,"Read answers aloud",20,321,250,34);
        aloud.Checked=true;
        Place(follow,"Listen after reply",275,321,250,34);
        follow.Checked=voice;
        Place(talk,"Speak",20,365,155,42);
        Place(reset,"Clear memory",190,365,160,42);
        var back=new Button();
        Place(back,"Back to commands",365,365,165,42);
        talk.BackColor=send.BackColor=Color.Teal;
        talk.ForeColor=send.ForeColor=Color.White;
        AcceptButton=send;
        CancelButton=back;
        back.Click+=(s,e)=>Close();
        reset.Click+=(s,e)=>{chat.Clear();input.Clear();output.Clear();state.Text="Conversation cleared";};
        talk.Click+=(s,e)=>Listen();
        send.Click+=(s,e)=>Submit();
        Shown+=(s,e)=>{if(voice)Listen();};
        FormClosing+=(s,e)=>{closed=true;ReleaseMic();client.Dispose();if(speaker!=null){speaker.SpeakAsyncCancelAll();speaker.Dispose();}};
    }
    void Place(Control c,string text,int x,int y,int w,int h)
    {
        c.Text=text;c.SetBounds(x,(c==orb || c==state)?y:y+181,w,h);Controls.Add(c);
    }
    void Busy(bool value,string text)
    {
        busy=value;
        if(!busy)orb.SetPhase(Phase.Quiet);
        state.Text=text;
        talk.Enabled=send.Enabled=input.Enabled=reset.Enabled=!value;
    }
    void ReleaseMic()
    {
        var old=mic;mic=null;
        if(old!=null) old.Dispose();
    }
    internal static SpeechRecognitionEngine Dictation()
    {
        var e=new SpeechRecognitionEngine();
        try {e.LoadGrammar(new DictationGrammar());return e;}
        catch {e.Dispose();throw;}
    }
    void Listen()
    {
        if(busy)return;
        Busy(true,"Starting microphone...");
        try
        {
            mic=Dictation();
            mic.AudioLevelUpdated+=(s,a)=>{if(s==mic)orb.Meter(a.AudioLevel);};
            mic.SetInputToDefaultAudioDevice();
            mic.InitialSilenceTimeout=TimeSpan.FromSeconds(10);
            mic.RecognizeCompleted+=(s,a)=>{
                if(closed || s!=mic)return;
                BeginInvoke((Action)delegate{
                    if(closed || s!=mic)return;
                    ReleaseMic();
                    Busy(false,"Try again or type a question");
                    if(a.Error!=null || a.Cancelled || a.Result==null)return;
                    input.Text=a.Result.Text;
                    if(string.Equals(input.Text.Trim().TrimEnd('.','!','?'),"back to commands",StringComparison.OrdinalIgnoreCase)){Close();return;}
                    if(a.Result.Confidence<0.45){state.Text="Check the words and press Send";return;}
                    Submit();
                });
            };
            mic.RecognizeAsync(RecognizeMode.Single);
            orb.SetPhase(Phase.Listening);
            state.Text="Listening - ask now or say Back to commands";
        }
        catch {ReleaseMic();Busy(false,"Dictation unavailable. Type your question instead.");}
    }
    void Ready()
    {
        if(closed)return;
        Busy(false,"Ready for a follow-up");
        if(follow.Checked) Listen();
    }
    async void Submit()
    {
        string question=input.Text.Trim();
        if(busy || question=="")return;
        orb.SetPhase(Phase.Thinking);
        Busy(true,"Thinking with local Qwen...");
        output.Clear();
        try {string reply=await chat.Ask(question,client);if(closed)return;output.Text=reply;}
        catch {if(!closed)Busy(false,"Check Ollama and the qwen2.5:1.5b model. Try again.");return;}
        if(closed)return;
        input.Clear();
        if(!aloud.Checked){Ready();return;}
        try
        {
            if(speaker==null){
                speaker=new SpeechSynthesizer();
                speaker.SpeakCompleted+=(s,e)=>{if(!closed)BeginInvoke((Action)(()=>Ready()));};
            }
            state.Text="Reading answer aloud";
            orb.SetPhase(Phase.Speaking);
            speaker.SpeakAsync(output.Text);
        }
        catch {Busy(false,"Audio unavailable. Read the answer below.");}
    }
}


