#pragma once
#include <cstring>

// What the city is doing, as the server names it, and what is said there. The server only picks
// the number of a line, so the words live here. The voice of line 3 of the crier is the file
// audio/voices/<language>/crier_3.wav (see audio/README.md; run scripts/city-voices.py after editing).
namespace MaskyrCity
{
    struct Text{const char* English;const char* Italian;};
    constexpr int Spoken=6;
    struct Scene{const char* Kind;Text Notice;Text Speaker;Text Lines[Spoken];};
    inline constexpr Scene Scenes[]={
        {"crier",{"The town crier calls the people to the square","Il banditore chiama la gente in piazza"},{"Crier","Banditore"},{
            {"Hear ye! By order of the Signoria of Florence!","Udite, udite! Per ordine della Signoria di Firenze!"},
            {"Grain is to be sold at one lira the bushel.","Il grano si venda a una lira lo staio, non un soldo di più."},
            {"No blades in the square after the Angelus.","Dopo l'Ave Maria nessuno porti lame in piazza."},
            {"Lost: a grey mule with a red saddlecloth!","Smarrita una mula grigia con la gualdrappa rossa!"},
            {"The war with Pisa goes well, says the Gonfalonier.","La guerra di Pisa va bene, dice il Gonfaloniere."},
            {"Whoever throws slops from a window pays five soldi!","Chi getta acque sporche dalla finestra paghi cinque soldi!"}}},
        {"preacher",{"A friar begins to preach","Un frate si mette a predicare"},{"Friar","Frate"},{
            {"Repent, Florence, while there is still time!","Pentiti, Firenze, finché ne hai il tempo!"},
            {"You wear velvet while the poor go barefoot.","Voi vestite di velluto e i poveri vanno scalzi."},
            {"Burn your dice and your mirrors!","Bruciate i dadi e gli specchi!"},
            {"I see masks everywhere. Who knows his neighbour?","Vedo maschere ovunque. Chi conosce più il suo vicino?"},
            {"The usurer counts florins; heaven counts sins.","L'usuraio conta fiorini, il cielo conta peccati."},
            {"Go home and make peace with your brother.","Tornate a casa e fate pace col fratello."}}},
        {"charlatan",{"A charlatan sets out his remedies","Un ciarlatano espone i suoi rimedi"},{"Charlatan","Ciarlatano"},{
            {"One sip and the gout is gone!","Un sorso solo e la gotta sparisce!"},
            {"Theriac of Venice, straight from the East!","Teriaca di Venezia, venuta dritta dal Levante!"},
            {"This ointment gave a canon back his hair!","Con quest'unguento un canonico ha rimesso i capelli!"},
            {"Against plague, toothache and jealous husbands!","Contro la peste, il mal di denti e i mariti gelosi!"},
            {"Not one florin, not half: four soldi!","Non un fiorino, non mezzo: quattro soldi!"},
            {"Who says it is water? Water is extra.","Chi dice che è acqua? L'acqua si paga a parte."}}},
        {"auction",{"An auction opens","Si apre un incanto"},{"Auctioneer","Venditore all'incanto"},{
            {"A Turkish carpet! Who opens at two florins?","Un tappeto turchesco! Chi apre a due fiorini?"},
            {"Three! I hear three from the man in red.","Tre! Sento tre da quello in rosso."},
            {"A bed with its curtains, hardly slept in.","Un letto con le cortine, quasi mai dormito."},
            {"Goods of a wool merchant gone to ruin!","Roba di un lanaiolo andato in rovina!"},
            {"Going once... twice... nobody? Shame on you.","E uno... e due... nessuno? Vergogna."},
            {"Sold! May it bring you better luck than him.","Aggiudicato! E che vi porti più fortuna che a lui."}}},
        {"edict",{"An edict is read out","Si legge un editto"},{"Notary","Notaio"},{
            {"In the year of Our Lord fifteen hundred and eight...","Nell'anno del Signore millecinquecentotto..."},
            {"...the duty on wine is raised by two soldi.","...la gabella del vino è cresciuta di due soldi."},
            {"Every household shall give a man to the militia.","Ogni casa dia un uomo all'ordinanza."},
            {"No clothes are to be washed at the fountain.","Alla fonte non si lavino panni."},
            {"Ten florins for news of the masked killer.","Dieci fiorini di taglia per l'assassino in maschera."},
            {"Given at the Palazzo, and let none plead ignorance.","Dato in Palagio, e nessuno alleghi ignoranza."}}},
        {"musicians",{"Musicians strike up","I suonatori attaccano"},{"Singer","Cantore"},{
            {"A carnival song, and all join the refrain!","Un canto carnascialesco, e tutti al ritornello!"},
            {"How fair is youth, that flies so fast...","Quant'è bella giovinezza, che si fugge tuttavia..."},
            {"Who would be merry, let him be...","Chi vuol esser lieto, sia..."},
            {"...of tomorrow nothing is certain.","...di doman non c'è certezza."},
            {"A coin for the lute, it has to eat too.","Una moneta per il liuto, che mangia anche lui."},
            {"Now a saltarello. Lift those feet!","Ora un saltarello. Alzate quei piedi!"}}},
        {"jugglers",{"Tumblers and jugglers take the square","Arrivano saltimbanchi e giocolieri"},{"Juggler","Saltimbanco"},{
            {"Five knives, and only two hands!","Cinque coltelli e due sole mani!"},
            {"Watch closely, sirs... and your purses too.","Signori, guardate bene... anche le borse."},
            {"Higher? You want it higher?","Più in alto? Volete più in alto?"},
            {"My brother did this once. Only once.","Mio fratello lo fece una volta. Una sola."},
            {"From Naples to Milan, never broke an egg!","Da Napoli a Milano mai rotto un uovo!"},
            {"Clap louder, or I stay up here!","Applaudite forte, o resto quassù!"}}},
        {"unveiling",{"A master unveils his new work","Un maestro scopre la sua nuova opera"},{"Painter","Pittore"},{
            {"Two years of work under this cloth.","Due anni di lavoro sotto questo telo."},
            {"The peacock has a hundred eyes, count them!","Il pavone ha cento occhi, contateli!"},
            {"Master Leonardo would have taken ten years.","Maestro Leonardo ci avrebbe messo dieci anni."},
            {"The ultramarine alone cost eight florins.","Solo l'azzurro d'oltremare è costato otto fiorini."},
            {"No, that is not your wife. Not entirely.","No, quella non è vostra moglie. Non del tutto."},
            {"Judge it from further back, I beg you.","Guardatela da più lontano, vi prego."}}},
        {"storyteller",{"A storyteller gathers listeners","Un cantastorie raduna gli ascoltatori"},{"Storyteller","Cantastorie"},{
            {"Hear how Orlando lost his wits for love.","Udite come Orlando perse il senno per amore."},
            {"There was a miller, and the miller had a secret...","C'era un mugnaio, e il mugnaio aveva un segreto..."},
            {"The Saracen drew his sword, bright as noon!","Il Saracino trasse la spada, lucente come il mezzodì!"},
            {"Seven years she waited at the window.","Sette anni ella attese alla finestra."},
            {"And under the mask... whom did he find?","E sotto la maschera... chi trovò?"},
            {"The ending tomorrow, for those who pay today.","Il finale domani, per chi paga oggi."}}},
        {"astrologer",{"An astrologer reads the stars","Un astrologo legge le stelle"},{"Astrologer","Astrologo"},{
            {"Saturn enters your house. Bar the door.","Saturno entra nella vostra casa. Chiudete l'uscio."},
            {"Beware of one who walks too calmly.","Guardatevi da chi cammina troppo tranquillo."},
            {"A son! Or a daughter. The stars are certain.","Un maschio! O una femmina. Le stelle ne son certe."},
            {"Lend no money on a Tuesday.","Di martedì non prestate denaro."},
            {"I foresaw your coming. Two soldi.","Sapevo che venivate. Fanno due soldi."},
            {"Someone in this square is not who he seems.","In questa piazza qualcuno non è chi sembra."}}},
        {"quarrel",{"A quarrel draws a ring of onlookers","Una lite raduna un cerchio di curiosi"},{"Quarrel","Lite"},{
            {"You have owed me three florins since Saint John!","Mi devi tre fiorini da San Giovanni!"},
            {"Your donkey ate my cabbages!","Il tuo ciuco ha mangiato i miei cavoli!"},
            {"Say that again, if you dare!","Ripetilo, se hai coraggio!"},
            {"I sold you cloth, not miracles!","Ti ho venduto panno, non miracoli!"},
            {"Hold me back, or I will ruin him!","Tenetemi, o lo rovino!"},
            {"Call the Eight! Call the watch!","Chiamate gli Otto! Chiamate le guardie!"}}},
        {"dice",{"A game of dice draws the idle","Una partita a dadi attira gli sfaccendati"},{"Player","Giocatore"},{
            {"Seven! Pay up.","Sette! Fuori i soldi."},
            {"These dice are loaded.","Questi dadi son truccati."},
            {"Once more. My luck is turning.","Ancora una. Mi gira la fortuna."},
            {"If the friar sees us, we are done for.","Se ci vede il frate, siamo spacciati."},
            {"I stake my cloak.","Mi gioco il mantello."},
            {"Hush! Here comes the watch.","Zitti! Arrivano le guardie."}}},
        {"tavern",{"The tavern spills into the street","L'osteria si riversa in strada"},{"Drinker","Avventore"},{
            {"To the Gonfalonier, may he pay our bill!","Al Gonfaloniere, che ci paghi il conto!"},
            {"This wine has met a great deal of water.","Questo vino ha conosciuto molta acqua."},
            {"Host, another jug!","Oste, un altro boccale!"},
            {"I saw a man leap from roof to roof, I swear.","Ho visto uno saltare da un tetto all'altro, giuro."},
            {"You saw it after the fourth cup.","L'hai visto dopo il quarto bicchiere."},
            {"Sing, before the curfew bell!","Cantiamo, prima che suoni il coprifuoco!"}}},
        {"alms",{"Bread is given to the poor","Si distribuisce il pane ai poveri"},{"Steward","Maestro di casa"},{
            {"One loaf each, and no pushing.","Un pane a testa, senza spingere."},
            {"My lord gives for the soul of his father.","Il padrone dona per l'anima di suo padre."},
            {"God bless this house!","Dio benedica questa casa!"},
            {"You again? You have had yours.","Ancora voi? Il vostro l'avete avuto."},
            {"There is broth for the sick.","C'è la minestra per gl'infermi."},
            {"Little ones first. Make way.","Prima i piccoli. Fate largo."}}},
        {"patrol",{"The guard changes its round","La guardia cambia il giro di ronda"},{"Corporal","Caporale"},{
            {"Make way for the watch!","Fate largo alla guardia!"},
            {"Eyes on the roofs.","Occhi ai tetti."},
            {"Two abreast, and keep step.","A due a due, e al passo."},
            {"A stabbing at the market. Look sharp.","Al mercato c'è stata una coltellata. Attenti."},
            {"You there, uncover your face!","Voi, scopritevi il volto!"},
            {"Move along, there is nothing to see.","Circolare, non c'è niente da vedere."}}},
        {"procession",{"A procession crosses the square","Una processione attraversa la piazza"},{"Prior","Priore"},{
            {"Make way for the banner of the saint.","Largo al gonfalone del santo."},
            {"Pray for us.","Prega per noi."},
            {"Bare your heads as we pass.","Scopritevi il capo al passaggio."},
            {"Candles high, and slowly.","Alte le candele, e piano."},
            {"We go to pray for rain.","Andiamo a chieder la pioggia."},
            {"Walk with us, there is room.","Venite con noi, c'è posto."}}},
        {"wedding",{"A wedding party goes by","Passa un corteo di nozze"},{"Guest","Invitato"},{
            {"Long live the bride and groom!","Evviva gli sposi!"},
            {"Sons and florins!","Figli maschi e fiorini!"},
            {"Her dowry would buy this square.","Con la sua dote si compra la piazza."},
            {"Sugared almonds for all!","Confetti per tutti!"},
            {"He has been trembling since morning.","Lui trema da stamattina."},
            {"To the banquet, before it gets cold!","Al banchetto, prima che si freddi!"}}},
        {"funeral",{"A funeral passes slowly","Passa lento un funerale"},{"Mourner","Dolente"},{
            {"He was a good man, when he paid.","Era un brav'uomo, quando pagava."},
            {"Grant him eternal rest.","L'eterno riposo donagli."},
            {"So sudden... and such a small wound.","Così all'improvviso... e una ferita così piccola."},
            {"Nobody saw who did it.","Nessuno ha visto chi è stato."},
            {"Softly, go softly.","Piano, fate piano."},
            {"The Misericordia brothers will see him home.","La Misericordia lo accompagna."}}},
        {"dance",{"Dancing begins round the fountain","Si balla in cerchio attorno alla fontana"},{"Dancing master","Maestro di ballo"},{
            {"Join hands, and to the left!","Le mani, e a sinistra!"},
            {"Bow to your partner.","La riverenza alla dama."},
            {"Faster, the drum is not tired!","Più svelti, il tamburo non è stanco!"},
            {"Mind the fountain!","Attenti alla fontana!"},
            {"That was my foot.","Quello era il mio piede."},
            {"Once more round!","Ancora un giro!"}}},
        {"merchant",{"A merchant arrives with his porters","Arriva un mercante con i facchini"},{"Merchant","Mercante"},{
            {"Gently with that bale, it is Flanders cloth!","Piano con quella balla, è panno di Fiandra!"},
            {"Six days on the road from Venice.","Sei giorni di strada da Venezia."},
            {"Pepper and cloves, count every sack.","Pepe e garofani, contate ogni sacco."},
            {"Mind your backs!","Largo, che pesa!"},
            {"The customs men took a third of it.","I gabellieri se ne son presi un terzo."},
            {"Who touches, buys.","Chi tocca compra."}}},
        {"water",{"The dyers call for water: a chain of buckets","I tintori chiedono acqua: catena di secchi"},{"Dyer","Tintore"},{
            {"Water for the vats, before the colour turns!","Acqua ai tini, prima che il colore si guasti!"},
            {"Pass it on, and do not spill it!","Passate, senza rovesciare!"},
            {"My arms are longer than this morning.","Ho le braccia più lunghe di stamattina."},
            {"That bucket has a hole.","Quel secchio è bucato."},
            {"Blue to the elbows, and never a thank you.","Blu fino ai gomiti, e mai un grazie."},
            {"Again! The big vat is still half empty.","Ancora! Il tino grande è mezzo vuoto."}}},
        {"laundry",{"The washing goes out on the terraces","Si stendono i panni sulle terrazze"},{"Maid","Fantesca"},{
            {"Pull that sheet tight!","Tira bene quel lenzuolo!"},
            {"The wind will take it all to the neighbours.","Il vento porta tutto ai vicini."},
            {"From up here you see the whole square.","Da quassù si vede tutta la piazza."},
            {"Who has been treading on my clean linen?","Chi ha pestato i miei panni puliti?"},
            {"People on the roofs again. What manners.","Ancora gente sui tetti. Che maniere."},
            {"Hurry, it looks like rain.","Svelta, che minaccia pioggia."}}},
        {"theft",{"Stop, thief! Somebody has robbed a stall","Al ladro! Hanno derubato un banco"},{"Stallholder","Bottegaio"},{
            {"Thief! Stop him! Stop that man!","Al ladro! Al ladro! Fermatelo!"},
            {"My takings! The whole morning's, gone!","L'incasso! Tutta la mattinata, sparita!"},
            {"He went up the wall like a cat!","È salito su per il muro come un gatto!"},
            {"Call the officers of the Eight!","Chiamate i famigli degli Otto!"},
            {"I saw him on the roofs, running that way.","L'ho visto sui tetti, correva di là."},
            {"Lock your strongboxes tonight, all of you.","Stanotte chiudete bene le casseforti, tutti."}}},
        {"dusk",{"Night has fallen on the square","È notte sulla piazza"},{"",""},{}}};
    // Ticks at thirty to the second, and metres.
    constexpr int NoticeTicks=240,LineTicks=210,SaidTicks=180;
    constexpr float Earshot=22.f;
    inline const Scene* Find(const char* Kind)
    {
        for(const auto& Each:Scenes)if(std::strcmp(Each.Kind,Kind)==0)return &Each;
        return nullptr;
    }
    constexpr int LineCount(const Scene& Each){return Each.Lines[0].English?Spoken:0;}
}
