using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

internal sealed partial class StudioWindow {
    // Stable identifiers, independent of translations and user-provided text.
    sealed class Hit {
        internal readonly string key,label,terms;
        internal readonly int section,left,top,part;
        internal Hit(string id,string name,int dest,int x,int y,string hints="",int group=0){
            key=id;label=name;section=dest;left=x;top=y;terms=hints;part=group;
        }
    }
    static readonly Hit[] settings218={
        new Hit("speed","Быстродействие",23,5,0,"диагностика замерить минуту память нагрузка rust usb температура"),
        new Hit("usb","Потеря USB",6,530,273,"отключение кабеля сон три минуты"),
        new Hit("timeout","Вне панели",6,530,134,"таймер сон экран меню телефона установка apk"),
        new Hit("wake","Будить при запуске и по USB",6,283,187,"монитор старт"),
        new Hit("day","Яркость днём",6,183,326),new Hit("night","Яркость ночью",6,530,326),
        new Hit("sync","Синхронизация по USB",14,283,43,"передача телефон"),
        new Hit("time","Заставка через",14,514,43,"задержка таймер секунд"),
        new Hit("pcdelay","Задержка ПК",14,514,178,"заставка"),
        new Hit("fade","Яркость при уходе",14,169,126,"затемнение телефона"),
        new Hit("scene","Заставка телефона",14,317,126,"свой файл видео"),
        new Hit("monitor","Заставка ПК",14,317,252,"мониторы свой файл видео"),
        new Hit("span","Режим показа",14,5,252,"мониторы расширить дублировать"),
        new Hit("pause","Пауза в игре",14,643,0),
        new Hit("plan","Наборы и расписание",14,238,328),
        new Hit("hand","Скорость жестов с ПК",22,641,6,"владелец распознавание лицо"),
        new Hit("v","Два пальца V",22,350,67,"скорость жестов удержание"),
        new Hit("fist","Кулак",22,350,116,"скорость жестов удержание"),
        new Hit("index","Указательный вверх",22,350,165,"скорость жестов удержание"),
        new Hit("thumb","Большой вверх",22,350,214,"скорость жестов удержание"),
        new Hit("buzz","Вибрация при распознавании",22,641,278,"жесты"),
        new Hit("drawer","Шторка · свайп снизу",11,641,56,"кнопки"),
        new Hit("mic","Звук · микрофон",11,5,98,"вход",1),
        new Hit("cover","Звук · обложка плеера",11,641,230,"музыка",1),
        new Hit("volume","Звук · громкость плеера",11,641,283,"музыка",1),
        new Hit("clip","Обмен · история текста",11,283,96,"буфер",3),
        new Hit("titles","Показывать названия чатов",3,645,319,"задачи трекер"),
        new Hit("checked","Время проверки",3,283,362,"задачи трекер"),
        new Hit("alert","Предупреждать при 80% контекста",3,645,362,"лимит"),
        new Hit("sound","Звук новых ответов",3,283,405,"задачи"),
        new Hit("rust","Телеметрия Rust",1,641,311,"приборы навибол ksp forza гонки"),
        new Hit("accent","Акцент",5,5,40,"цвет"),
        new Hit("font","Шрифт интерфейса",5,5,146),
        new Hit("restart","Отложить перезапуск во время игры",4,641,413,"обновление"),
        new Hit("history","История настроек",4,355,0,"восстановить профиль различия резервная копия",2)
    };
    void Open218(Hit h){
        if(h.section==11){toolTab=h.part;toolProfile=-1;}
        if(h.section==4)about217=h.part;
        flightEditor=h.section==1;
        Navigate(h.section);
        int x=h.left,y=h.top;
        if(h.key=="rust"&&d.Instruments.Game==1){x=5;y=0;}
        var target=At218(page,Px(x+9),Px(y+10));
        if(target!=null){
            target.Focus();
            // The highlight is temporary and does not change any value.
            var bounds=page.RectangleToClient(target.RectangleToScreen(target.ClientRectangle));
            bounds.Inflate(3,3);
            var view=page;
            PaintEventHandler highlight=(s,e)=>{using(var pen=new Pen(accent,Math.Max(1,Px(2))))e.Graphics.DrawRectangle(pen,bounds);};
            view.Paint+=highlight;view.Invalidate();
            var blink=new Timer{Interval=3500};
            blink.Tick+=(s,e)=>{blink.Stop();blink.Dispose();if(!view.IsDisposed){view.Paint-=highlight;view.Invalidate();}};
            blink.Start();
        }
        Say(h.key=="rust"&&d.Instruments.Game==1?"Выберите KSP 1 или гонки. Для No Man’s Sky используется журнал.":pages[h.section]+"   /   "+h.label);
    }
    static Control At218(Control root,int x,int y){
        foreach(Control item in root.Controls)if(item.Bounds.Contains(x,y)){
            if(item is ComboBox||item is Button||item is TextBox)return item;
            return At218(item,x-item.Left,y-item.Top);
        }
        return null;
    }
    static string Canon218(string s){return s.ToLowerInvariant().Replace('ё','е');}
    void Find217(){
        var field=Input("",5,2,450,60,v=>{});
        var list=new Panel{Bounds=R(5,55,697,400),AutoScroll=true,BackColor=back};page.Controls.Add(list);
        var path=Path.Combine(Release.Root,"favorites.txt");
        var stars=new HashSet<string>();
        try{if(File.Exists(path))stars.UnionWith(File.ReadAllLines(path).Intersect(settings218.Select(h=>h.key)));}catch{}
        bool only=false;Action first=null,refresh=null;
        var filter=B(page,"Только избранное",468,2,228,37,()=>{only=!only;refresh();});
        refresh=()=>{
            ResetControls(list);list.AutoScrollPosition=Point.Empty;int y=0;first=null;
            filter.Text=only?"Показать все":"Избранное  ·  "+stars.Count;
            var query=Canon218(field.Text).Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            Func<string,bool> match=s=>query.All(term=>Canon218(s).Contains(term));
            foreach(var h in settings218.OrderByDescending(item=>stars.Contains(item.key))){
                bool marked=stars.Contains(h.key);
                if((only&&!marked)||!match(pages[h.section]+" "+h.label+" "+h.terms))continue;
                Action open=()=>Open218(h);if(first==null)first=open;
                B(list,pages[h.section]+"    /    "+h.label,0,y,595,38,open);
                var b=B(list,marked?"★":"☆",606,y,54,38,()=>{
                    if(!stars.Remove(h.key))stars.Add(h.key);
                    try{Directory.CreateDirectory(Release.Root);File.WriteAllLines(path,stars);}catch{Say("Не удалось сохранить избранное.");}
                    refresh();
                },marked);
                b.AccessibleName=(marked?"Из избранного · ":"В избранное · ")+h.label;
                y+=44;
            }
            string[] hints={"кнопки приложения","приборы навибол ksp nms гонки","обои видео для телефона","лимиты контекст","версия автор разработчик история обновления","цвет шрифт","диагностика связь usb","температура заряд","камера жесты","экран","таймер","звук микрофон шторка шаблоны обмен шапка","рабочий экран","проекты","свой файл фото видео заставка ПК яркость задержка уход","поиск","домой","панель","мониторы расписание наборы","жесты и уход","codex","система","скорость распознавания вибрация камера","диагностика производительность cpu usb память"};
            if(!only)for(int i=0;i<pages.Length;i++){
                int j=i;if(j==15||!match(pages[j]+" "+hints[j]))continue;
                Action open=()=>{if(j==23)Navigate(j);else Jump217(j);};if(first==null)first=open;
                B(list,"Раздел   /   "+pages[j],0,y,660,38,open);y+=44;
            }
            if(y==0)L(list,only?"Нажмите звезду рядом с нужной настройкой в общем списке.":"Ничего не найдено. Попробуйте другое слово.",5,0,650,55,10,true);
        };
        field.TextChanged+=(s,e)=>refresh();
        field.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter&&first!=null){e.SuppressKeyPress=true;first();}};
        refresh();if(IsHandleCreated)BeginInvoke((Action)(()=>{if(!field.IsDisposed)field.Focus();}));
    }
    static string Sections218(DeckConfig a,DeckConfig b){
        var js=new System.Web.Script.Serialization.JavaScriptSerializer();
        var diff=new List<string>();
        Action<string,object,object> check=(name,x,y)=>{if(js.Serialize(x)!=js.Serialize(y))diff.Add(name);};
        check("Устройство",a.Monitor,b.Monitor);check("Отошёл",a.AwayKey(),b.AwayKey());
        check("Пульт",a.Profiles,b.Profiles);check("Команды",a.Tools,b.Tools);
        check("Оформление",new[]{a.Accent,a.Face,a.Clock},new[]{b.Accent,b.Face,b.Clock});
        check("Жесты",a.Bindings,b.Bindings);check("Приборы и камера",a.Instruments,b.Instruments);
        check("Codex",new object[]{a.Pins,a.Tracker,a.Schedule},new object[]{b.Pins,b.Tracker,b.Schedule});
        if(diff.Count==0)return a.Json()==b.Json()?"Совпадает с редактором":"Другие параметры";
        return String.Join(" · ",diff.Take(3))+(diff.Count>3?" …":"");
    }
    internal static string Fields219(DeckConfig a,DeckConfig b){
        var changes=new List<string>();
        Action<string,object,object> check=(name,x,y)=>{
            if(!object.Equals(x,y))changes.Add(name+"   "+x+" → "+y);
        };
        Func<bool,string> on=x=>x?"вкл.":"выкл.";
        check("Вне панели",a.Monitor.OutsideSeconds+" с",b.Monitor.OutsideSeconds+" с");
        check("Потеря USB",a.Monitor.Disconnect+" с",b.Monitor.Disconnect+" с");
        check("Днём",a.Monitor.Day+" %",b.Monitor.Day+" %");
        check("Ночью",a.Monitor.Night+" %",b.Monitor.Night+" %");
        check("Монитор",on(a.Monitor.Enabled),on(b.Monitor.Enabled));
        check("Сон при блокировке",on(a.Monitor.Lock),on(b.Monitor.Lock));
        check("Синхронизация",on(a.Instruments.Sync),on(b.Instruments.Sync));
        check("Отошёл",on(a.Instruments.Away),on(b.Instruments.Away));
        check("Задержка панели",a.Instruments.Delay+" с",b.Instruments.Delay+" с");
        check("Заставка на ПК",on(a.PcAway),on(b.PcAway));
        check("Задержка ПК",a.PcAwayDelay+" с",b.PcAwayDelay+" с");
        check("Размещение",DisplayPlan.Modes[a.AwayPlan.Mode],DisplayPlan.Modes[b.AwayPlan.Mode]);
        var rates=new[]{"Авто","30 кадров/с","60 кадров/с"};
        check("Частота",rates[a.AwayPlan.Rate],rates[b.AwayPlan.Rate]);
        for(int i=0;i<2;i++){
            var x=a.AwayPlan.Items[i];var y=b.AwayPlan.Items[i];
            check("Экран "+(i+1),DisplayScene.Names[x.Kind],DisplayScene.Names[y.Kind]);
            check("Затемнение "+(i+1),x.Dim+" %",y.Dim+" %");
        }
        return "Из копии → в открытые настройки\n\n"+(changes.Count>0?String.Join("\n",changes):"Таймеры, яркость, режимы и параметры экранов совпадают.")+
          "\n\nРазделы   /   "+Sections218(a,b)+"\n\nПути к файлам и содержимое кнопок скрыты.";
    }
    void History218(){
        L(page,"Профили на этом ПК   /   отличия от открытых настроек",5,55,686,36,11);
        int y=104;
        foreach(var file in DeckConfig.Copies218().Where(File.Exists)){
            try{
                var old=DeckConfig.Read(File.ReadAllText(file));
                L(page,File.GetLastWriteTime(file).ToString("dd.MM   HH:mm:ss")+"    "+Sections218(old,d),5,y,376,38,9);
                B(page,"Сравнить",386,y,142,38,()=>MessageBox.Show(this,Fields219(old,d),"Изменения профиля",MessageBoxButtons.OK,MessageBoxIcon.Information));
                B(page,"Вернуть",537,y,156,38,()=>{
                    if(MessageBox.Show(this,"Заменить профиль выбранной копией? Несохранённые правки будут потеряны. Игровые клавиши останутся текущими.","TaktDex",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                    try{
                        if(old.Instruments.Sync)old.Instruments.Stamp=Guid.NewGuid().ToString("N");
                        apply(old,games);Close();
                    }catch(Exception e){Say(e.Message);}
                });
            }catch{L(page,"Копия недоступна",5,y,515,38,10,true);}
            y+=51;
        }
        if(y==104)L(page,"Предыдущих копий пока нет.",5,y,680,38,11);
        L(page,"Перед сохранением запоминаются до пяти версий. Камера и шаблон владельца остаются на устройстве.",5,371,682,78,10,true);
    }
}
