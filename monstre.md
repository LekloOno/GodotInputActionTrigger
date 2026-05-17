Hi !

It's been a week since I'm trying to figure out a nice input handling plugin in Godot. It initially started from me trying to refacto some old garbage code, but I realized input was a very big deal, and a relevant simple refacto wasn't really possible, or would quickly break with scale.

So, I started trying to figure out a nice well rounded plugin to handle all the common pitfalls I'll have to handle.

The list of specific situations is large, but i'll mention those i noticed were important.


**Gameplay actions should work in isolation**  
and be completely decouplated from the way they are triggered (so notably, inputs) so that such trigger behavior can easily be edited, and tested in minimalistic structures.


**Gameplay actions should work in composition**  
Isolation is important for editability and testing, but ultimately, we will most likely want to centralize a clear strict and deterministic authority on how they should be composed.

**We need various ways to buffer inputs**  
To make the behavior of such buffers easily configurable.

**Inputs should be shareable across the system**  
Because various actions could take place from the same input (for example, a jump and a ledge climb initiated from the same input action)

**We need explicit rules on how inputs are shared**  
Otherwize we could run in unwanted call duplication, yet we might actually want such duplication in some scenarios. So we need clear, editable, rules.

I'll use a simple jump + ledgeclimb use case to further explain these constraints.


# Some concrete examples

> Skip this if you feel you already know very well all intricated cases we tend to run in when handling inputs

I have a ledgeclimb and a jump. Both are triggered from the same input, let's say input action "jump" which is tied to the space bar.

## Isolation

First, I'l dive in the two actions in isolation, and what kind of configuration must already be possible.

### Jump

Let's first talk about the jump.

#### Simplest setup

Initially, we just want a simple interraction :  

```
-- I press space bar.

If I'm on the ground
- I jump.
Otherwise
- Nothing happens.

```

#### Buffer

Later, i might want to buffer jumps !  
```
-- I press space bar.

If I'm on the ground
- I jump.
Otherwise
- I buffer the jump.

Then, in parallel.

-- When I land on ground, Consume buffer

If there's a buffered input
- Try again to jump
Otherwise
- Nothing happens.
```

We introduced a trigger - the on landing trigger, and a buffer.

But most importantly, we introduced a buffer, which can already imply many things.

#### Buffer Configuration

The buffer can have various behaviors.

**Lifetime Free**  
Maybe we want the buffered input to be freed after some time. If you jump way before you land, you don't want the jump to be successful when landing.

**InputEvent Free**
Maybe you want the buffer to free when you release space bar - so you'd have to keep holding space bar until you land.

**Queue**  
Maybe you want to buffer multiple inputs, if you press 3 times, you will jump three times.

There might be some further desired behaviors.


## Ledgeclimb

Now, we want to add the ledgeclimb. It could work exactly like the jump described above, a simple press signal, or maybe a buffer (but here the trigger would be "whenever it is possible to ledgeclimb"), etc.

### Holdable ?
In my case, I would like ledge climb to rather be "holdable".

As long as space bar is pressed and I can ledgeclimb, I ledgeclimb.

But maybe I want this to work only once. As long as I hold space bar, I can ledgeclimb, but once I do, I have to release the space bar and press again.

## Composition

The ideas stated before are not so hard to implement, even in an editable way. We can use a data driven approach, where buffer are built from buffer resources, with various parameters to enable different kinds of behavior ! This is what I initially did.

But now, comes some more complicated things.

If we both have a ledge climb and a jump, in the same scene, there's many things we want to address -

### Explicit Determinism

First, as stated in the main goals, we need a way to compose them more strictly. Instead of having them shoot independantly from inputs and triggers, we need a single authority trigger, that uses the previously described structure.

Indeed, whether ledgeclimb or jump gets the priority can change significantly the behavior of our controller.


### Shared inputs

Since the ledge climb and jump might use different buffering rules, it means they are buffering something that comes from the same input event differently. The wanted relation of this duplication can vary too.

For example, in my case, I wish the hold ledge climb to cancel a jump intent, but not the opposite.

That is, if we have a hold ledge climb -
I'm in the air and press space bar - an intent is buffered for both the jump and ledge climb.

I get next to a ledge, I consume the ledge climb buffer, and perform the ledgeclimb.

But now, when I finish the ledge climb, I land on the ground, and, although I have pressed space bar only once, I jump ! since I buffered a jump intent too.

So you'd say - easy, simply consider these intent as one single consumeable one.

But, I don't want the jump to cancel ledge climb on the other hand. If i jump in air, then land on ground, I jump, and if my space bar is still held, I should also be able to ledgeclimb when I reach a ledge.

So, the way inputs are tied can vary - we need a way to explicitly define the way intents/signals are tied, but this should not depend on knowing what other intent might exist (so it should not be "ledge climb cancels jump, jump do not cancel ledge climb", since input handling should be decouplated from actions, and actions should work in isolation)


# My current approach - Graph Pipeline : Shared Input - Trigger - Action

So the current approach I took is as this quick diagram shows.

For now, I left the editor-part aside, until I can figure out a clean architecture that seems to handle everything it needs to, as it's complicated enough as is. I'll then think about how to integrate it well in Godot.

The idea is -

## InputManager

It receives the `InputEvent` from Godot, and ties them to an `InputContext`.  
It sends this event and context to some Producers.

> ### `IInputContext`
>
> Stores context information about a produced input, to be safely shared accross the system. 
> 
> It allows to tie different produced signals to the same context, such that consuming one can stops others from being consumed - to address the sharing rules problem.

## `IProducer<T> : IProducer`

Producers receive `InputEvent`/`InputContext` pairs from the `InputManager`.

It uses the event to try to produce `T` signal, and ties such signal to the context in a `ISharedInput<T>`.

It then sends such shared input to its listenning `Trigger<T>`.

> ### `ISharedInput<T>`
>
> Holds a produced signal T, paired with its context.  
> 
> It exposes methods to try and retrieve the signal in accordance to the input context state.


## `ITrigger<T>`

Receives a `ISharedInput<T>`, and try to transmit the underlying `T` signal to an `Action<T>` under the context state, and its own set of consumption/guarding rules.


## `IAction<T>`

Something that, under a given signal T, tries to perform an action, returning true or false whether the action was successful.

A typical "signal" would be a "BinarySignal" Enum which is either Start or Stop.

It could be a Vector2 for a mouse movement, or a simple Unit Signal for a one shot action.

## `IBuffer<T>`

Stores `ISharedInput<T>` for later use.

## `TriggerBuffer<T>`

A trigger buffer is a hybrid of `ITrigger<T>`, `Buffer<T>`, and `IAction`, where `IAction` is a generalization of `IAction<Unit>`, that is action that can be triggered with no specific signal.

The idea is -

`ITrigger<T>` - when it receives a `ISharedInput<T>`, it acts as a usual Trigger, by checking if it can retrieve the signal from this input, and transmit it to its action.

`IBuffer<T>` - if it could retrieve the signal, but the action was not successfull, it buffers the shared input in its buffer.

`IAction` - External callers can then trigger it, so that it will fetch in its buffer, and try to call its action again.



# Conclusion

So, this is the base idea I'm restarting with.

I did some base implementations, I can share the repository branch if you need to read further how I intent to bind all of this together.

This is quite a complex subject, so I want to exchange and discuss about it with you.

Notably
- what do you think about this architecture idea ?
- what are things this architecture would not handle that could be required ?
- do you think that could later bind well in the editor ?
- any more thoughts or ideas are welcome