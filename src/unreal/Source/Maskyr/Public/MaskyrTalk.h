#pragma once
#include <cstdint>

// What people sitting together talk about in 1508. Nothing comes from the server and nothing is tied
// to a body: the seat and the match clock pick the words, so everyone in a match hears the same talk.
// The voice of line 3 of "dome" would be audio/voices/<language>/chat_dome_3.wav; 6 is the answer to
// the question and 7 the reply to the remark (see audio/README.md; run scripts/city-voices.py after editing).
namespace MaskyrTalk
{
    struct Text{const char* English;const char* Italian;};
    // Lines two people trade about one subject.
    constexpr int Spoken=6;
    // Ticks at thirty a second: a line, how long it stays, and the pause before the next subject.
    constexpr int LineTicks=150,SaidTicks=132,PauseTicks=120;
    constexpr int TopicTicks=Spoken*LineTicks+PauseTicks;
    // Metres within which a talk is overheard, and within which someone facing it has joined it.
    constexpr double Earshot=3.5,Company=2.2;
    struct Topic{const char* Key;Text Lines[Spoken];Text Question,Answer,Remark,Reply;};
    inline constexpr Topic Topics[]={
        {"sistine",{
            {"Have you heard? The Pope has called Michelangelo to Rome.","Hai sentito? Il Papa ha chiamato Michelangelo a Roma."},
            {"To carve him a tomb?","Per scolpirgli il sepolcro?"},
            {"No, to paint a ceiling. A whole chapel!","Macché: per dipingere una volta. Una cappella intera!"},
            {"A sculptor with a brush? He will grumble all day.","Uno scultore col pennello? Brontolerà da mane a sera."},
            {"He left us the David. Let Rome have the rest.","A noi ha lasciato il Davide. Il resto se lo tenga Roma."},
            {"The giant in the square? My boy is afraid of it.","Il gigante in piazza? Il mio figliolo ne ha paura."}},
            {"Is the David really all one block?","Il Davide è davvero tutto d'un pezzo?"},
            {"One block, and a spoiled one. Others had given it up.","Un blocco solo, e guasto: altri ci avevan rinunciato."},
            {"I saw them move it. Four days through the streets.","L'ho visto trasportare: quattro giorni per le vie."},
            {"On greased beams, with a guard against stones at night.","Sui travi unti, e con le guardie contro i sassi la notte."}},
        {"leonardo",{
            {"Messer Leonardo has gone back to Milan.","Messer Leonardo se n'è tornato a Milano."},
            {"And the battle he was painting in the Palazzo?","E la battaglia che dipingeva in Palagio?"},
            {"Half on the wall, half dripped off it.","Mezza sul muro e mezza colata giù."},
            {"He tries new colours. They do not always dry.","Prova colori nuovi. Non sempre si asciugano."},
            {"He has been painting a merchant's wife for years too.","E son anni che ritrae la moglie d'un mercante."},
            {"Monna Lisa del Giocondo. Her husband may wait.","Monna Lisa del Giocondo. Il marito aspetti pure."}},
            {"Is it true he writes backwards?","È vero che scrive al rovescio?"},
            {"Right to left, left handed. You need a mirror.","Da destra a manca, con la mancina. Ci vuole lo specchio."},
            {"They say he buys caged birds to set them free.","Dicono che compri uccelli in gabbia per liberarli."},
            {"And then he stands watching how they fly.","E poi sta lì a guardare come volano."}},
        {"dome",{
            {"Look at the dome. Nobody believed it would stand.","Guarda la cupola. Nessuno credeva che stesse su."},
            {"Raised with no wooden frame to hold it.","Tirata su senza armatura di legno."},
            {"Brunelleschi laid the bricks like a herring's bones.","Il Brunelleschi murò i mattoni a spina di pesce."},
            {"And made two domes, one inside the other.","E fece due cupole, una dentro l'altra."},
            {"The golden ball went up when my father was young.","La palla dorata la misero che mio padre era giovane."},
            {"Now they are building a gallery round the drum.","Ora rifanno il ballatoio intorno al tamburo."}},
            {"How did they lift all those stones?","Come li alzarono tutti quei sassi?"},
            {"With a hoist and oxen, that went up and down without turning them.","Con un argano a buoi che saliva e scendeva senza voltarli."},
            {"From up there you must see the whole valley.","Di lassù si deve vedere tutta la valle."},
            {"And every neighbour's washing. Best not to look.","E i panni di tutti i vicini. Meglio non guardare."}},
        {"pisa",{
            {"The war with Pisa drags on.","La guerra con Pisa va per le lunghe."},
            {"Fourteen years. In there they eat what they find.","Quattordici anni. Là dentro mangian quel che trovano."},
            {"The Gonfalonier wants it finished.","Il Gonfaloniere la vuole finita."},
            {"Machiavelli has made soldiers of the peasants.","Il Machiavello ha fatto soldati i contadini."},
            {"Our own men, not hired swords.","Uomini nostri, non soldati a prezzo."},
            {"Hired swords run when the pay runs out.","Quelli a prezzo scappano quando finiscono i denari."}},
            {"Did they not try to turn the Arno away from Pisa?","Non provarono a levare l'Arno ai pisani?"},
            {"They dug for weeks. The river went back to its bed.","Scavarono per settimane. L'Arno tornò nel suo letto."},
            {"My cousin has joined the militia.","Il mio cugino s'è messo nell'ordinanza."},
            {"Then pray his boots are better than his pay.","Allora prega che abbia scarpe migliori della paga."}},
        {"bread",{
            {"Bread has gone up again.","Il pane è rincarato un'altra volta."},
            {"The baker blames the grain, the grain blames the rain.","Il fornaio incolpa il grano, e il grano la pioggia."},
            {"Go to market early, before the best is gone.","Va' al mercato di buon'ora, prima che il meglio sparisca."},
            {"I did. Eels from the Arno and one sad cabbage.","Ci sono stato: anguille d'Arno e un cavolo malinconico."},
            {"Bread in the soup and one bowl feeds two.","Col pane nella minestra, una scodella sfama due."},
            {"And tomorrow you warm it up again.","E domani la si riscalda."}},
            {"Where do you find good oil?","Dove si trova l'olio buono?"},
            {"From the friars, if you confess first and pay after.","Dai frati, se prima ti confessi e poi paghi."},
            {"Our bread has no salt in it.","Il nostro pane non ha sale."},
            {"Salt pays duty. We have learnt to like it so.","Il sale paga gabella. Ci siamo avvezzati."}},
        {"america",{
            {"The world has grown, did you know?","Il mondo s'è allargato, lo sapete?"},
            {"Vespucci, from Ognissanti, says there is a new land.","Il Vespucci d'Ognissanti dice che c'è una terra nuova."},
            {"A German printed a map and called it America.","Un tedesco ha stampato una carta e l'ha chiamata America."},
            {"After a Florentine! The Genoese will be furious.","Dal nome d'un fiorentino! I genovesi saran furibondi."},
            {"Parrots, gold, and people who wear nothing.","Pappagalli, oro, e gente che va senza panni."},
            {"No cloth? The wool guild will not be pleased.","Senza panni? L'Arte della Lana non sarà contenta."}},
            {"Would you sail there?","Tu ci andresti per mare?"},
            {"I get sick crossing the Arno.","Io patisco a passare l'Arno."},
            {"Columbus got there first.","Ci arrivò prima il Colombo."},
            {"But he thought it was the Indies. Vespucci looked twice.","Ma credeva fosse l'India. Il Vespucci ha guardato meglio."}},
        {"friar",{
            {"Ten years since they burnt the friar in the square.","Son dieci anni che il frate l'arsero in piazza."},
            {"Speak low. Some still weep for him.","Parla piano. C'è chi lo piange ancora."},
            {"He had us burn our mirrors and our songs.","Ci fece bruciare specchi e canzoni."},
            {"They say a painter or two threw their own work in.","Dicono che qualche pittore ci buttasse i suoi quadri."},
            {"Now we sing carnival songs again.","Ora si tornano a cantare i canti carnascialeschi."},
            {"And every May someone leaves flowers where he died.","E ogni maggio qualcuno sparge fiori dove morì."}},
            {"Did you ever hear him preach?","Tu l'hai mai sentito predicare?"},
            {"Once. The cathedral full to the doors, and not a cough.","Una volta. Duomo pieno fin sulla porta, e non un colpo di tosse."},
            {"He wanted a Florence of saints.","Voleva una Firenze di santi."},
            {"Florence prefers a bit of noise.","Firenze preferisce un po' di chiasso."}},
        {"lions",{
            {"Did you hear the lions last night?","Avete sentito i leoni stanotte?"},
            {"The Signoria's, behind the Palazzo.","Quelli della Signoria, dietro il Palagio."},
            {"A new cub means good times, they say.","Se nasce un leoncino, vengon tempi buoni, dicono."},
            {"And who pays for their meat? We do.","E la carne chi la paga? Noi."},
            {"Lorenzo had a giraffe once. Taller than a balcony.","Il Magnifico ebbe una giraffa. Più alta d'un balcone."},
            {"It took apples from ladies at first floor windows.","Prendeva le mele dalle dame alla finestra."}},
            {"What became of the giraffe?","E la giraffa che fine fece?"},
            {"It struck its head on a beam. A palace is no place for it.","Batté il capo in una trave. Un palazzo non è casa sua."},
            {"I would not feed a lion from my window.","Io dalla finestra un leone non lo sfamerei."},
            {"With your window it would have to stoop.","Alla tua finestrella dovrebbe chinarsi."}},
        {"bridge",{
            {"Never cross the Ponte Vecchio at noon in August.","D'agosto, a mezzogiorno, sul Ponte Vecchio non si passa."},
            {"The butchers! The stink knocks you into the river.","I beccai! Il puzzo ti butta in Arno."},
            {"What they cannot sell goes straight out the back.","Quel che non vendono lo buttan giù dal di dietro."},
            {"And the dyers turn the water red and blue.","E i tintori fanno l'acqua ora rossa ora turchina."},
            {"Yet our cloth is the finest from here to Flanders.","Però i nostri panni sono i migliori di qui alle Fiandre."},
            {"Tell that to the fish.","Ditelo ai pesci."}},
            {"Which dye costs the most?","Qual è la tinta più cara?"},
            {"Crimson, got from tiny insects. Only the great wear it.","Il chermisi, che si cava da certi bachini. Roba da signori."},
            {"I saw a gentleman all in crimson.","Ho visto un signore tutto in chermisi."},
            {"Then he surely owes someone money.","Allora ha debiti con qualcuno, di certo."}},
        {"books",{
            {"My neighbour has bought a printed book.","Il mio vicino ha comprato un libro a stampa."},
            {"A little one from Venice, to carry in a sleeve.","Di quelli piccoli di Venezia, da tener nella manica."},
            {"Dante in your sleeve! Who would have thought it.","Dante nella manica! Chi l'avrebbe detto."},
            {"We drove him out, and now we quote him.","L'abbiam cacciato, e ora lo citiamo."},
            {"Ravenna keeps his bones and will not give them back.","Ravenna si tien le ossa e non le rende."},
            {"Would you, after the way we used him?","E tu le renderesti, dopo come l'abbiam trattato?"}},
            {"Can you read?","Tu sai leggere?"},
            {"Enough to know what I owe.","Quanto basta per sapere quel che devo."},
            {"'Midway along the journey of our life'...","«Nel mezzo del cammin di nostra vita»..."},
            {"...I found myself in a dark alley. Behind the tavern.","...mi ritrovai in un chiasso oscuro. Dietro la taverna."}},
        {"feast",{
            {"For Saint John's the whole city will be out.","Per San Giovanni tutta la città è per strada."},
            {"The horses racing through the streets!","Il palio dei barberi per le vie!"},
            {"And the painted candles carried to the Baptistery.","E i ceri dipinti portati al Battistero."},
            {"Last year I lost two florins on a bay.","L'anno passato ci persi due fiorini su un baio."},
            {"Bet on the young men playing football instead.","Scommetti piuttosto sui giovani che giocano al calcio."},
            {"Where a broken nose is a point of honour.","Dove un naso rotto è un punto d'onore."}},
            {"Who will win the race?","Chi vincerà la corsa?"},
            {"The one the others do not trip.","Quello che gli altri non fanno inciampare."},
            {"The doors of the Baptistery shine like gold.","Le porte del Battistero rilucon come oro."},
            {"Ghiberti gave them twenty seven years. Look slowly.","Il Ghiberti ci spese ventisette anni. Guardale con comodo."}},
        {"roofs",{
            {"Someone was on the roofs again last night.","Stanotte c'era di nuovo qualcuno sui tetti."},
            {"A cat.","Un gatto."},
            {"A cat with a purse and a dagger?","Un gatto con la borsa e il pugnale?"},
            {"They say he rides the wool hoists to get up.","Dicono che salga con le carrucole della lana."},
            {"Lock your chest and sleep on it.","Serra il cassone e dormici sopra."},
            {"I do. My back complains more than the thief would.","Lo faccio. Si lamenta più la schiena che il ladro."}},
            {"Did you see him?","Tu l'hai visto?"},
            {"Masked, quick and gone. Like half of Florence.","Mascherato, lesto e sparito. Come mezza Firenze."},
            {"I hide my florins in a loaf.","Io i fiorini li tengo in una pagnotta."},
            {"Then I shall buy my bread elsewhere.","Allora il pane lo compro altrove."}},
    };
    constexpr int Count=static_cast<int>(sizeof(Topics)/sizeof(Topics[0]));

    // One piece of furniture, from where it stands in whole decimetres.
    constexpr std::uint32_t Seed(int X,int Y,int Height)
    {
        return (static_cast<std::uint32_t>(X)*73856093u)^(static_cast<std::uint32_t>(Y)*19349663u)^
            (static_cast<std::uint32_t>(Height)*83492791u);
    }
    // Different seats are at different points of their talk.
    constexpr long long Clock(std::uint32_t Piece,int Tick){return static_cast<long long>(Tick<0?0:Tick)+Piece%TopicTicks;}
    constexpr int TopicAt(std::uint32_t Piece,int Tick,int Changes)
    {
        return static_cast<int>((Piece/7u+static_cast<std::uint32_t>(Clock(Piece,Tick)/TopicTicks)+
            static_cast<std::uint32_t>(Changes<0?0:Changes))%static_cast<std::uint32_t>(Count));
    }
    // The line being said, or -1 in a pause.
    constexpr int LineAt(std::uint32_t Piece,int Tick)
    {
        const int At=static_cast<int>(Clock(Piece,Tick)%TopicTicks);
        return At<Spoken*LineTicks&&At%LineTicks<SaidTicks?At/LineTicks:-1;
    }
    // Someone standing or sitting at (X,Y) metres from a seat is before it, within reach of its talk.
    constexpr bool Before(double X,double Y,double FaceX,double FaceY)
    {
        return X*X+Y*Y<=Company*Company&&X*FaceX+Y*FaceY>=.45;
    }
    // A player's question or remark, and how long the answer stays.
    constexpr double AskSeconds=3.2,AnswerSeconds=8.0;
}
