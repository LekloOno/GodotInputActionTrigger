Déjà, la liste des contraintes de bases -


**Les actions de gameplay doivent fonctionner en isolation**  
et être complètement découplées de la manière dont elles sont déclenchées (donc par exemple, des inputs) de sorte à ce qu'on puisse éditer les mécanismes de trigger indépendamment de l'action, et aussi de sorte à ce que soit facilement testable (je drag and drop mon action dans une scène toute seule, et je peux tester sans extra dépendances)


**Les actions de gameplay doivent fonctionner en composition**  
En veut de l'isolation pour l'editabilité le testing, mais in fine, les actions seront probablement centralisé derrière une authorité unique et déterministe. Dans quel ordre passer par quel parties de la pipeline, actions prioritaires, etc.

**Des moyens divers de buffer**  
On veut des buffers, aux comportement variable et facilement éditable.

**Les inputs doivent être partageable dans le système**  
Plusieurs actions peuvent provenir d'un même input (comme un saut et un ledgeclimb qui seraient initié par le même input)

**Et donc des règles de partage explicites**  
Nécessaire pour décrire comment les inputs doivent être duppliqués où résolus. On a besoin de règles claires et éditables.

En dessous, je décris un exemple relativement simple avec une mécanique de saut et de ledgeclimb.

Je montre d'abord ce qu'on voudrait que le plugin permette en isolation, puis en composition.


# Some concrete examples

Le saut et le ledge climb sont tous les deux déclenchés par le même input. Par exemple, une input action "jump", qui est lié à la barre espace.

## Isolation

### Jump

#### Simplest setup

La configuration la plus simple à laquelle on pourrait penser serait la suivante :

```
-- J'appuye sur la barre espace.

Si je suis au sol (logique de l'action)
- Je saute.
Sinon
- Rien ne se passe.
```

#### Buffer

Plus tard, peut être que je voudrais ajouter un système de buffer.

```
-- J'appuye sur la barre espace.

Si je suis au sol (logique de l'action)
- Je saute.
Autrement
- Je stocke le saut en buffer.

En parallèle :

-- Quand j'atteris, je consomme le buffer

S'il y avait quelque chose à consommer
- J'essaye à nouveau de sauter.
Sinon
- Rien ne se passe.
```

On a besoin donc de buffers, et de déclencheur qui consomme les buffer.

Le buffer en lui même implique déjà beaucoup de choses.

#### Configuration d'un Buffer

On peut attendre de très diverses choses d'un buffer.

**Durée de vie**  
Peut-être que l'on souhaite que le buffer ne soit valide que pour un certains temps. Si je saute bien trop longtemps avant d'atterir, le saut ne va malgré tout pas fonctionner, je n'ai qu'une certaine marge d'erreur.

**Inputs**
Peut être que d'autres inputs peuvent causer l'invalidation d'un buffer. Par exemple, si je lâche la barre espace, le buffer est vidé, il faudrait maintenir la barre espace pour que le saut reste en buffer.

**Queue**  
Peut être que l'on souhaite stocker une séquence d'input, dans une queue.

On peut probablement imaginer de très nombreux autres scénarios.  
Il faut donc qu'il soit, par design, simple de changer ce comportement.


## Ledgeclimb

Le méchanisme de déclenchement du ledge climb pourrait être le même qu'un de tous ceux proposés pour le saut. Simplement au moment du press, ou en buffer (mais qui utilerai un autre déclencheur du buffer "dès que tu peux ledgeclimb" ).

Je vais en explorer un autre encore, qui est celui qui est actuellement implémenté dans mon projet.

### Holdable ?
Dans mon cas, le ledge climb est "maintenable".

Tant que l'input de saut est enfoncé, il est possible de ledgeclimb.

Peut-être qu'on pourrait vouloir faire en sorte que cela ne fonctionne qu'une fois, c'est à dire que tant que j'ai la barre enfoncé, je peux, mais une fois que je ledgeclimb une fois, l'input est consommé, et il faut donc que je relâche puis represse l'input pour pouvoir à nouveau ledgeclimb.

## Composition

Maintenant arrive les choses plus compliqués.

S'il on a les deux, dans la même scène, il y a beaucoup de questions que l'on peut se poser.

### Déterminisme explicite

D'abord, on a besoin d'un moyen de les composer strictement.

Si les deux restent indépendants, on ne sait pas qui s'exécutera en premier, on veut une source claire d'autorité, même dans un même tick, la priorité peut changer significativement le comportement final.

### Productions diverses

Le ledge climb et le saut n'interprète pas les input event de la même manière.  
Le saut récupère simplement les "press" event, et les consomment un à un (éventuellement les buffers), mais le ledge climb veut pouvoir les "hold".

### Inputs partagés

Puisque le ledge climb et le saut utilisent des règles de production et de buffering différentes, cela signifie que l'on stocke des choses différentes produites à partir du même event.

Les relations d'une telle duplications elles-aussi peuvent varier, et doivent être explicitable.

Par exemple, dans mon cas, je souhaite que lorsqu'un ledge climb réussisse, cela empêche un saut de se produire à partir du même input event, mais pas l'inverse. Sinon, la situation suivante pourrait survenir :

```
-- Je suis dans les airs, et j'appuye sur la barre espace.

Le ledgeclimb ne fonctionne pas, et buffer donc l'intent.
Le saut non plus, il buffer aussi l'intent.

-- Je tombe, et j'arrive proche d'un rebord.

Je peux donc ledgeclimb.
Je consomme l'intent de ledgeclimb.
- Le ledge climb réussi.

-- J'atteris donc sur le rebord, je touche le sol

Je consomme donc aussi l'intent de saut.
- Je saute.
```

Je n'ai appuyé qu'une fois sur la bar espace, mais j'ai fait deux actions.

La solution est simple ! On consomme les input en fonction de leur input event d'origine !

Oui mais non, comme je l'ai dit, je veux que le ledgeclimb empêche le saut, mais pas l'inverse, si dans le scénario, j'avais d'abord touché le sol, puis atteint un rebord, je veux que le joueur saute, arrive au rebord, et puisse ledgeclimb sans avoir pour autant rappuyé sur la barre espace.

On voit donc que la façon dont les inputs sont liés doit pouvoir varier.  

Il faut que l'on puisse précisémment définir les règles de partage, mais puisque l'on doit aussi avoir un système qui fonctionne en composition comme en isolation, ces règles ne doivent pas connaître l'environnement, càd, ça ne peut pas être simplement "le ledgeclimb annule le saut, le saut n'annule pas le ledge climb".

Il faut définir des règles de relations générales.

# Mon approche - Pipeline en graphe

Pour l'instant, je laisse de côté la partie Godot-editeur, jusqu'à ce que je puisse trouver une architecture propre et fonctionnel qui semble gérer tout ce dont je pourrai avoir besoin, puisque c'est déjà bien assez compliqué comme ça.

Je réflechirai à l'intégration dans godot ensuite.

## InputManager

C'est le point d'entrée des InputEvent.

Il les reçoit, et les lie à un `InputContext`.
Il envoie ensuite cette paire aux `Producers`.

> ### `IInputContext`
>
> Stocke les information de contexte d'un input event, pour pouvoir être partagé dans le système. 
> 
> Il permet ensuite de liée plusieurs signaux à un même contexte, pour permettre d'établir les règles et état de partage.

## `IProducer<T> : IProducer`

Ils reçoivent des paires `InputEvent`/`InputContext` depuis l'`InputManager`.

L'event est utilisé pour essayer de produire un `T` signal. Ce signal est lié au contexte dans un `ISharedInput<T>`.

Ce shared input est envoyé aux `Trigger<T>` qui l'écoutent.

> ### `ISharedInput<T>`
>
> Il contient un signal T, couplé à son contexte "de production".  
> 
> Il expose notamment des méthodes pour tenter de récupérer le signal, si l'état du contexte et les règles utilisées le permettent.


## `ITrigger<T>`

Ils reçoivent des `ISharedInput<T>`, et essayent de transmettre le signal `T` contenu à une `Action<T>`, selon l'état du contexte, et ses propres règles de consommation/guard.


## `IAction<T>`

C'est quelque chose qui, d'après un signal T, essaye de faire une "action", en renvoyant vrai ou faux selon si l'action est un succès.

Un exemple de "signal" serait un "BinarySignal" Enum - soit Start soit Stop.

Ca pourrait aussi être un Vector2 pour un mouvement de souris par exemple.

## `IBuffer<T>`

Il stocke des `ISharedInput<T>` pour être utilisés plus tard.

## `TriggerBuffer<T>`

C'est un hybride de `ITrigger<T>`, `Buffer<T>`, and `IAction`, où `IAction` la généralisation de `IAction<Unit>`, une action qui est déclenchée sans donnée de signal.

L'idée derrière :

`ITrigger<T>` - Quand il reçoit un `ISharedInput<T>`, il agit comme une Trigger, c'est à dire qu'il essaye de récupérer le signal du shared input, puis le transmet à son action.

`IBuffer<T>` - S'il a réussi à récupérer le signal, mais que l'action a échouée, il stocke le shared input dans le buffer.

`IAction` - Ensuite, des appelant externes peuvent provoquer la consomation du buffer. Le trigger buffer va récupérer le shared input stocker, et tenter à nouveau de transmettre le signal à son action.


# D'autres contraintes typiques

Pour les actions qui ont un début et une fin par exmple, on peut vouloir varier entre un système de "toggle" ou de "hold".

Par exemple pour un sprint, on peut vouloir le configurer de sorte à ce qu'il faille maintenir la touche associé enfoncé pour sprint, ou bien plutôt appuyer une fois pour commencer, une seconde fois pour arrêter.

Une difficulté supplémentaire étant qu'il faut que le système de trigger réagisse à l'environnement. Par exemple, si un autre évènement fait que le sprint s'arrête, le trigger doit être au courant, pour qu'il ne soit pas désynchronisé.

Il semblerait donc qu'un tel comportement soit la responsabilité d'un trigger plutôt que d'un producer ?