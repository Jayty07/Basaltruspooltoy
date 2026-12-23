// writes Gen.cs: stand-ins for every Unity / VRChat type the build touches, with the same signatures (from the real libraries), empty bodies
using System; using System.IO; using System.Linq; using System.Collections.Generic; using System.Reflection; using System.Text; using System.Runtime.CompilerServices;
class G{
 static Dictionary<string,Type> set=new(); static Dictionary<string,HashSet<string>> mem=new(); static HashSet<string> hand; static List<Assembly> A=new();
 static string Key(Type t)=>t.FullName;
 static bool U(Type t)=>t.Assembly.GetName().Name is string n&&(n.StartsWith("Unity")||n.StartsWith("VRC")||n.StartsWith("SDK"));
 static string N(Type t){ if(t.IsByRef) return N(t.GetElementType()); if(t.IsArray) return N(t.GetElementType())+"["+new string(',',t.GetArrayRank()-1)+"]"; if(t.IsPointer) return N(t.GetElementType())+"*"; if(t.IsGenericParameter) return t.Name; if(t==typeof(void)) return "void"; if(t==typeof(object)) return "object";
  string s=(t.IsNested?N(t.DeclaringType):"global::"+t.Namespace)+"."; string n=t.Name; int k=n.IndexOf('`'); if(k>0) n=n.Substring(0,k)+"<"+string.Join(",",t.GetGenericArguments().Select(N))+">"; return s+n; }
 static bool Known(Type t){ if(t.IsByRef||t.IsArray) return Known(t.GetElementType()); if(t.IsPointer) return false; if(t.IsGenericParameter) return true; if(t.IsGenericType&&t.GetGenericArguments().Any(x=>!Known(x))) return false; if(t.Assembly.GetName().Name.StartsWith("Unity")||U(t)) return set.ContainsKey(Key(t.IsGenericType?t.GetGenericTypeDefinition():t)); return t.Assembly.GetName().Name!="UniTask"; }
 static string Id(string s)=>"@"+s;
 static string Def(ParameterInfo p){ if(!p.IsOptional) return ""; object v=p.RawDefaultValue; var t=p.ParameterType; if(v==null||v is DBNull||v is Missing) return " = default"; if(t.IsEnum) return " = ("+N(t)+")("+Convert.ToInt64(v)+")"; if(v is bool b) return b?" = true":" = false"; if(v is string s) return " = \""+s.Replace("\\","\\\\").Replace("\"","\\\"").Replace("\n","\\n")+"\""; if(v is float f) return " = "+(float.IsInfinity(f)?(f>0?"float.PositiveInfinity":"float.NegativeInfinity"):float.IsNaN(f)?"float.NaN":f.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"f"); return " = ("+N(t)+")("+Convert.ToString(v,System.Globalization.CultureInfo.InvariantCulture)+")"; }
 static string Ps(MethodBase m)=>string.Join(", ",m.GetParameters().Select(p=>(p.IsOut&&p.ParameterType.IsByRef?"out ":p.ParameterType.IsByRef?(p.IsIn?"in ":"ref "):p.IsDefined(typeof(ParamArrayAttribute),false)?"params ":"")+N(p.ParameterType)+" "+Id(p.Name??"a")+Def(p)));
 static string Outs(MethodBase m)=>string.Join("",m.GetParameters().Where(p=>p.IsOut&&p.ParameterType.IsByRef).Select(p=>Id(p.Name)+"=default; "));
 static void Emit(StringBuilder b,Type t,string ind){
  string nm=t.Name; int k=nm.IndexOf('`'); if(k>0) nm=nm.Substring(0,k)+"<"+string.Join(",",t.GetGenericArguments().Skip(t.DeclaringType?.GetGenericArguments().Length??0).Select(x=>x.Name))+">";
  if(t.IsEnum){ b.AppendLine($"{ind}{(t.IsDefined(typeof(FlagsAttribute),false)?"[System.Flags] ":"")}public enum {nm} : {N(Enum.GetUnderlyingType(t))} {{ {string.Join(", ",t.GetFields(BindingFlags.Public|BindingFlags.Static).Select(f=>Id(f.Name)+"="+Convert.ToString(f.GetRawConstantValue())))} }}"); return; }
  if(typeof(Delegate).IsAssignableFrom(t)){ var i=t.GetMethod("Invoke"); b.AppendLine($"{ind}public delegate {N(i.ReturnType)} {nm}({Ps(i)});"); return; }
  bool st=t.IsValueType, stat=t.IsAbstract&&t.IsSealed; var bas=t.BaseType; string bs=(!st&&!stat&&bas!=null&&bas!=typeof(object))?" : "+N(bas):""; bool disp=typeof(IDisposable).IsAssignableFrom(t)&&!(bas!=null&&typeof(IDisposable).IsAssignableFrom(bas)); if(disp) bs+=bs==""?" : System.IDisposable":", System.IDisposable";
  b.AppendLine($"{ind}public {(stat?"static ":"")}partial {(st?"struct":"class")} {nm}{bs} {{"); string i2=ind+" ";
  var want=mem.TryGetValue(Key(t),out var w)?w:new HashSet<string>(); const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly; bool Vis(MethodBase m)=>m.IsPublic||m.IsFamily||m.IsFamilyOrAssembly;
  if(disp) b.AppendLine(i2+"public "+(st?"":"virtual ")+"void Dispose(){}");
  foreach(var f in t.GetFields(F)) if((st&&!f.IsStatic&&f.IsPublic||want.Contains(f.Name))&&Known(f.FieldType)){ var ft=f.FieldType; b.AppendLine($"{i2}public {(f.IsStatic||f.IsLiteral?"static ":"")}{N(ft)} {Id(f.Name)}{(!st&&ft.IsGenericType&&ft.GetGenericTypeDefinition()==typeof(List<>)?" = new()":"")};"); }
  foreach(var e in t.GetEvents(F)) if(want.Contains("add_"+e.Name)||want.Contains("remove_"+e.Name)) b.AppendLine($"{i2}public {(e.AddMethod.IsStatic?"static ":"")}event {N(e.EventHandlerType)} {Id(e.Name)};");
  foreach(var p in t.GetProperties(F)) if((want.Contains("get_"+p.Name)||want.Contains("set_"+p.Name))&&p.GetIndexParameters().Length==0&&Known(p.PropertyType)) b.AppendLine($"{i2}public {((p.GetMethod??p.SetMethod).IsStatic?"static ":"")}{N(p.PropertyType)} {Id(p.Name)} {{ get; set; }}");
  bool ctor0=false; foreach(var c in t.GetConstructors(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance)) if(Vis(c)&&c.GetParameters().All(p=>Known(p.ParameterType))){ int n=c.GetParameters().Length; if(n==0){ if(st) continue; ctor0=true; } else if(!want.Contains(".ctor")) continue; b.AppendLine($"{i2}public {t.Name.Split('`')[0]}({Ps(c)}){(st?" : this()":"")} {{ {Outs(c)}{(n>0?$"Hand.Ctor(this{string.Concat(c.GetParameters().Where(p=>!p.ParameterType.IsByRef).Select(p=>", "+Id(p.Name)))});":"")} }}"); }
  if(!ctor0&&!st&&!stat) b.AppendLine($"{i2}public {t.Name.Split('`')[0]}() {{ }}");
  foreach(var m in t.GetMethods(F)){ if(!want.Contains(m.Name)||m.IsSpecialName||!Vis(m)||!m.GetParameters().All(p=>Known(p.ParameterType))||!Known(m.ReturnType)) continue; string g=m.IsGenericMethodDefinition?"<"+string.Join(",",m.GetGenericArguments().Select(x=>x.Name))+">":""; b.AppendLine($"{i2}public {(m.IsStatic?"static ":"virtual ").Replace(st&&!m.IsStatic?"virtual ":"\0","")}{N(m.ReturnType)} {m.Name}{g}({Ps(m)}) {{ {Outs(m)}{(m.ReturnType==typeof(void)?"":"return default;")} }}"); }
  foreach(var n in set.Values.Where(x=>x.DeclaringType==t&&!hand.Contains(Key(x)))) Emit(b,n,i2);
  b.AppendLine(ind+"}"); }
 static void Main(string[] a){
  var dirs=a.Skip(2).ToArray(); var files=dirs.SelectMany(d=>Directory.GetFiles(d,"*.dll",SearchOption.AllDirectories)).GroupBy(Path.GetFileName).ToDictionary(g=>g.Key,g=>g.First());
  AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{ var n=new AssemblyName(e.Name).Name+".dll"; return files.TryGetValue(n,out var f)?Assembly.LoadFrom(f):null; };
  hand=new(File.ReadAllLines(a[1]).SelectMany(l=>{ int k=l.IndexOf("//@"); return k<0?new string[0]:l.Substring(k+3).Split(' ',StringSplitOptions.RemoveEmptyEntries); }));
  foreach(var l in File.ReadAllLines(a[0])){ var p=l.Split("  "); var q=p[0].Split('|'); var asm=Assembly.LoadFrom(files[q[0]+".dll"]); var t=asm.GetType(q[1]); if(t==null){ Console.Error.WriteLine("?? "+l); continue; } set[Key(t)]=t; if(p.Length>1&&p[1]!="") (mem.TryGetValue(Key(t),out var s)?s:mem[Key(t)]=new()).Add(p[1]); }
  foreach(var t in set.Values.ToList()) for(var b=t;b!=null&&U(b);b=b.BaseType){ var c=b.IsGenericType?b.GetGenericTypeDefinition():b; set[Key(c)]=c; for(var d=c.DeclaringType;d!=null;d=d.DeclaringType) set[Key(d)]=d; }
  var o=new StringBuilder("#pragma warning disable\n"); foreach(var ns in set.Values.Where(t=>!t.IsNested&&!hand.Contains(Key(t))).GroupBy(t=>t.Namespace)){ o.AppendLine($"namespace {ns.Key} {{"); foreach(var t in ns) Emit(o,t," "); o.AppendLine("}"); }
  // types nested in a handwritten one
  foreach(var t in set.Values.Where(t=>t.IsNested&&hand.Contains(Key(t.DeclaringType))&&!hand.Contains(Key(t)))){ o.AppendLine($"namespace {t.Namespace} {{ public partial {(t.DeclaringType.IsValueType?"struct":"class")} {t.DeclaringType.Name} {{"); Emit(o,t,"  "); o.AppendLine("} }"); }
  Console.Write(o); }
}
