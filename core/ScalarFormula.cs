using System.Globalization;
namespace Aether.Physics;

// Small arithmetic language. No reflection, scripts, unbounded loops or host calls.
public sealed class ScalarFormula
{
    private readonly List<(string Op,double Value)> _code=[];
    private readonly string _text;
    private int _i;
    private int _depth;
    public bool UsesSpeed {get;private set;}
    public bool UsesTime {get;private set;}
    public ScalarFormula(string text)
    {
        if(text.Length>320)throw new ArgumentException("公式最多 320 个字符。");
        _text=text;
        Parse(0);
        Skip();
        if(_i!=text.Length||_code.Count>180)throw Error();
    }
    private void Skip(){while(_i<_text.Length&&char.IsWhiteSpace(_text[_i]))_i++;}
    private char Peek(){Skip();return _i<_text.Length?_text[_i]:'\0';}
    private bool Take(char c){if(Peek()!=c)return false;_i++;return true;}
    private ArgumentException Error()=>new($"公式第 {_i+1} 位附近无法解析。可用 r、m1、m2、v、t、r0、p、g。");
    private void Parse(int minimum)
    {
        if(++_depth>32)throw Error();
        char c=Peek();
        if(Take('-')){Parse(3); _code.Add(("neg",0));}
        else if(Take('+'))Parse(3);
        else if(Take('(')){Parse(0);if(!Take(')'))throw Error();}
        else if(char.IsAsciiDigit(c)||c=='.'){
            int s=_i;while(_i<_text.Length&&(char.IsAsciiDigit(_text[_i])||_text[_i]=='.'))_i++;
            if(_i<_text.Length&&_text[_i] is 'e' or 'E'){
                _i++;if(_i<_text.Length&&_text[_i] is '+' or '-')_i++;
                while(_i<_text.Length&&char.IsAsciiDigit(_text[_i]))_i++;
            }
            if(!double.TryParse(_text[s.._i],NumberStyles.Float,CultureInfo.InvariantCulture,out double val)||!double.IsFinite(val))throw Error();
            _code.Add(("num",val));
        }else if(char.IsAsciiLetter(c)){
            int s=_i;while(_i<_text.Length&&char.IsAsciiLetterOrDigit(_text[_i]))_i++;
            var name=_text[s.._i].ToLowerInvariant();
            if(name is "sin" or "cos" or "exp" or "log" or "abs" or "sqrt" or "tanh" or "min" or "max"){
                if(!Take('('))throw Error();
                Parse(0);
                if(name is "min" or "max"){if(!Take(','))throw Error(); Parse(0);}
                if(!Take(')'))throw Error();
            }else if(name is not ("r" or "r0" or "m1" or "m2" or "v" or "t" or "p" or "g" or "pi" or "e"))throw Error();
            UsesSpeed|=name=="v";
            UsesTime|=name=="t";
            _code.Add((name,0));
        }else throw Error();
        while(true){
            c=Peek();
            int power=c switch{ '+' or '-'=>1, '*' or '/'=>2, '^'=>4, _=>-1};
            if(power<minimum)break;
            _i++;
            Parse(c=='^'?power:power+1);
            _code.Add((c.ToString(),0));
        }
        _depth--;
    }
    public double Eval(double r,double m1,double m2,double v,double t,double r0,double p,double g)
    {
        Span<double> s=stackalloc double[184];int n=0;
        foreach(var (op,value) in _code){
            if(op is "+" or "-" or "*" or "/" or "^" or "min" or "max"){
                double b=s[--n],a=s[--n];
                s[n++]=op switch{"+"=>a+b,"-"=>a-b,"*"=>a*b,"/"=>a/b,"^"=>Math.Pow(a,b),"min"=>Math.Min(a,b),_=>Math.Max(a,b)};
            }else if(op is "neg" or "sin" or "cos" or "exp" or "log" or "abs" or "sqrt" or "tanh"){
                double a=s[--n];
                s[n++]=op switch{"neg"=>-a,"sin"=>Math.Sin(a),"cos"=>Math.Cos(a),"exp"=>Math.Exp(a),"log"=>Math.Log(a),"abs"=>Math.Abs(a),"sqrt"=>Math.Sqrt(a),_=>Math.Tanh(a)};
            }else s[n++]=op switch{"num"=>value,"r"=>r,"r0"=>r0,"v"=>v,"t"=>t,"g"=>g,"p"=>p,"m1"=>m1,"m2"=>m2,"pi"=>Math.PI,_=>Math.E};
            if(!double.IsFinite(s[n-1])){
                string reason=op switch{
                    "/"=>"除数为零或商溢出", "sqrt"=>"根号内不能为负", "log"=>"对数的输入必须大于零",
                    "^"=>"幂运算超出实数域或溢出", "exp"=>"指数溢出", _=>$"运算 {op} 超出数值范围"
                };
                throw new SimulationFault($"公式{reason}（r={r:G6}，v={v:G6}，t={t:G6}）。");
            }
        }
        return s[0];
    }
}
