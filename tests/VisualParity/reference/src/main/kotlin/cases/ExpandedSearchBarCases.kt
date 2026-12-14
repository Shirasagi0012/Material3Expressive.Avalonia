@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class, androidx.compose.ui.InternalComposeUiApi::class, androidx.compose.ui.ExperimentalComposeUiApi::class)
@file:Suppress("INVISIBLE_MEMBER", "INVISIBLE_REFERENCE")
package parity

import androidx.compose.foundation.clickable
import androidx.compose.foundation.focusable
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.input.pointer.*
import androidx.compose.foundation.background
import androidx.compose.animation.core.*
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.input.TextFieldState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.Saver
import androidx.compose.runtime.saveable.SaverScope
import androidx.compose.ui.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.key.*
import androidx.compose.ui.navigationevent.BackNavigationEventInput
import androidx.compose.ui.platform.*
import androidx.compose.ui.unit.*
import androidx.compose.ui.window.DialogProperties
import androidx.compose.ui.window.PopupProperties
import kotlinx.coroutines.*
import kotlinx.serialization.Serializable

@Serializable data class ExpandedSearchBarConfig(val expanded:Boolean=true,val dark:Boolean=false,val rtl:Boolean=false,
    val hostWidth:Int=420,val hostHeight:Int=600,val contentHeight:Double=40.0,val inputWidth:Double=360.0,
    val inputHeight:Double=56.0,val custom:Boolean=false,val action:String="none",val motion:String="default",val anchor:Boolean=true,
    val tonalElevation:Double=0.0,val shadowElevation:Double=0.0,val gap:Boolean=false,val noScrim:Boolean=false,val fullScreen:Boolean=false,val insets:Boolean=false,val contained:Boolean=false,val filledInput:Boolean=false,val appBar:Boolean=false,val shape:String="none",val dropdownShape:String="none",val stableShapeDefaults:Boolean=false,
    val dismissOnEscape:Boolean=true,val dismissOnPointerOutside:Boolean=true,val enableDismissalAfterAttempt:Boolean=false,val clippingEnabled:Boolean=false,val anchorTop:Int=24,val platformWidth:Boolean=false,val consumeOutside:Boolean=true,val query:String?=null,val popupFirst:Boolean=false)

@ParitySuite("expanded-search-bar")
class ExpandedSearchBarCases {
    @ParityScenario("presentation") suspend fun capture(writer:CaptureWriter) {
        val c=writer.readConfig<ExpandedSearchBarConfig>()
        val backLayout = if (c.action == "back-layout") FullScreenBackLayout() else null
        val empty=PlatformContext.Empty()
        val withInsets = c.action == "system-bars" || c.action == "safe-drawing"
        var keyboard by mutableStateOf(if (withInsets) PlatformInsets(bottom=900) else PlatformInsets.Zero)
        var bars by mutableStateOf(if (withInsets) PlatformInsets(left=73, top=99, right=85, bottom=48) else PlatformInsets.Zero)
        var usePlatformInsets by mutableStateOf(true)
        val context=object:PlatformContext by empty {
            override val windowInsets = object : PlatformWindowInsets {
                override val systemBars get() = bars
                override val ime get() = keyboard
            }
            override val windowInfo=object:WindowInfo by empty.windowInfo {
                override val containerSize=IntSize(c.hostWidth*ComposeHost.RenderScale,c.hostHeight*ComposeHost.RenderScale)
                override val isWindowFocused=true
            }
        }
        lateinit var state:SearchBarState
        var restored by mutableStateOf<SearchBarState?>(null)
        lateinit var scope:CoroutineScope
        var x by mutableStateOf(16); var y by mutableStateOf(c.anchorTop)
        var inputWidth by mutableStateOf(c.inputWidth)
        var contentHeight by mutableStateOf(c.contentHeight)
        var anchor by mutableStateOf(c.anchor)
        var shapeKind by mutableStateOf(c.shape)
        var dismissOnEscape by mutableStateOf(c.dismissOnEscape)
        var dismissOnPointerOutside by mutableStateOf(c.dismissOnPointerOutside)
        var platformWidth by mutableStateOf(c.platformWidth)
        var consumeOutside by mutableStateOf(c.consumeOutside)
        var focusable by mutableStateOf(c.action != "popup-focus")
        var rootKeys = 0
        var popupKeys = 0
        val rootFocus = FocusRequester()
        var presses = 0
        var releases = 0
        var clicks = 0
        var wheels = 0
        var clippingEnabled by mutableStateOf(c.clippingEnabled)
        val bar=Probe(); val popup=Probe(); val input=Probe(); val results=Probe()
        ComposeHost(writer,c.hostWidth,c.hostHeight,context).use { host ->
            val navigation=BackNavigationEventInput()
            val dispatcher=context.architectureComponentsOwner.navigationEventDispatcherOwner.navigationEventDispatcher
            dispatcher.addInput(navigation)
            try {
                host.mount {
                    MaterialTheme(colorScheme=if(c.dark)darkColorScheme()else lightColorScheme(),motionScheme=MotionScheme.expressive()) {
                        CompositionLocalProvider(LocalLayoutDirection provides if(c.rtl)LayoutDirection.Rtl else LayoutDirection.Ltr) {
                            val initial=if(c.expanded)SearchBarValue.Expanded else SearchBarValue.Collapsed
                            val defaultState=if(c.motion=="gap-default")rememberSearchBarWithGapState(initial)else if(c.contained)rememberContainedSearchBarState(initial)else rememberSearchBarState(initial)
                            state=restored ?: remember { when(c.motion) {
                                "tween"->SearchBarState(initial,tween(400,50,LinearEasing),tween(300,easing=LinearEasing),tween(200,100,LinearEasing),tween(150,easing=LinearEasing))
                                "overshoot"->SearchBarState(initial,spring(.4f,120f),spring(.4f,120f))
                                "content"->SearchBarState(initial,snap(),snap(),tween(1000,easing=LinearEasing),tween(1000,easing=LinearEasing))
                                else->defaultState
                            } }
                            scope=rememberCoroutineScope()
                            val query = c.query?.let { remember { TextFieldState(it) } }
                            @Composable fun field(modifier: Modifier, width: Double, filled: Boolean = false, main: Boolean = false) {
                                if (c.action == "popup-focus") {
                                    val target = if (main) modifier.focusRequester(rootFocus) else modifier
                                    Marker(target.onKeyEvent {
                                        if (it.key == Key.A && it.type == KeyEventType.KeyDown) {
                                            if (main) rootKeys++ else popupKeys++
                                            true
                                        } else false
                                    }.focusable(), width, c.inputHeight, filled)
                                } else if (query == null) Marker(modifier, width, c.inputHeight, filled)
                                else MaterialTheme(typography = Typography(fontFamily = CaseDefaults.font(writer))) {
                                    SearchBarDefaults.InputField(textFieldState = query, searchBarState = state, onSearch = {},
                                        modifier = modifier, placeholder = { Text("Search") })
                                }
                            }
                            // Keep both producer forms as a diagnostic control. Pre-reading this
                            // composable getter did not remove the default-to-custom lifetime gap.
                            val defaultInputShape=if(c.stableShapeDefaults)SearchBarDefaults.inputFieldShape else null
                            val customShape=if(shapeKind!="none")carouselTestShape(shapeKind)else null
                            val colors=if(c.custom)SearchBarDefaults.colors(containerColor=Color.Yellow,dividerColor=Color.Red)else SearchBarDefaults.colors()
                            val popupProperties=PopupProperties(focusable=focusable,usePlatformInsets=usePlatformInsets,consumePointerInputOutside=consumeOutside,clippingEnabled=clippingEnabled,usePlatformDefaultWidth=platformWidth,dismissOnBackPress=dismissOnEscape,dismissOnClickOutside=dismissOnPointerOutside)
                            val dialogProperties=DialogProperties(dismissOnBackPress=dismissOnEscape,dismissOnClickOutside=dismissOnPointerOutside)
                            val page = Modifier.fillMaxSize().background(Color.White)
                            val parent = if (c.action == "parent-consumption" || c.action == "safe-drawing")
                                page.consumeWindowInsets(WindowInsets(left=4.dp, top=8.dp, right=6.dp, bottom=10.dp)) else page
                            val fullScreenInsets: @Composable () -> WindowInsets = {
                                when {
                                    c.insets -> WindowInsets(left=12.dp,top=20.dp,right=24.dp,bottom=16.dp)
                                    c.action == "safe-drawing" -> SearchBarDefaults.fullScreenWindowInsets
                                    else -> WindowInsets(0)
                                }
                            }
                            Box(parent) {
                                if (c.action == "outside-consumption" || c.action == "outside-wheel")
                                    Box(Modifier.fillMaxSize().onPointerEvent(PointerEventType.Press) { presses++ }
                                        .onPointerEvent(PointerEventType.Release) { releases++ }
                                        .onPointerEvent(PointerEventType.Scroll) { wheels++ }
                                        .clickable(interactionSource = null, indication = null) { clicks++ })
                                @Composable fun ContainedPopup() = ExpandedFullScreenContainedSearchBar(state=state,inputField={ field(input.modifier(),c.inputWidth,c.filledInput) },modifier=popup.modifier(),
                                    properties=dialogProperties,
                                    collapsedShape=customShape ?: if(c.custom)RoundedCornerShape(12.dp)else (defaultInputShape ?: SearchBarDefaults.inputFieldShape),colors=if(c.custom)colors else SearchBarDefaults.containedColors(state),
                                    windowInsets=fullScreenInsets,
                                    tonalElevation=c.tonalElevation.toFloat().dp,shadowElevation=c.shadowElevation.toFloat().dp) {
                                    Box(results.modifier().fillMaxWidth().height(contentHeight.toFloat().dp).background(Color.Blue))
                                }
                                if(c.contained && c.popupFirst) ContainedPopup()
                                if(anchor)Box(Modifier.padding(start=x.dp,top=y.dp)) {
                                    if(c.appBar) AppBarWithSearch(
                                        state=state,inputField={ field(Modifier,inputWidth) },
                                        shape=customShape ?: (defaultInputShape ?: SearchBarDefaults.inputFieldShape),
                                        navigationIcon={Box(Modifier.size(48.dp).background(Color.Red))},
                                        actions={Box(Modifier.size(48.dp).background(Color.Red))},windowInsets=WindowInsets(0)
                                    ) else SearchBar(state=state,inputField={ field(Modifier,inputWidth,main=true) },modifier=bar.modifier(),
                                        shape=customShape ?: if(c.custom)RoundedCornerShape(12.dp)else (defaultInputShape ?: SearchBarDefaults.inputFieldShape),colors=colors,
                                        tonalElevation=c.tonalElevation.toFloat().dp,shadowElevation=c.shadowElevation.toFloat().dp)
                                }
                                if (backLayout != null) {
                                    backLayout.Mount(state, c.contained, popup.modifier(), fullScreenInsets,
                                        input = { field(input.modifier(), c.inputWidth, c.filledInput) }) {
                                        Box(results.modifier().fillMaxWidth().height(contentHeight.toFloat().dp).background(Color.Blue))
                                    }
                                } else if(c.contained) {
                                    if(!c.popupFirst) ContainedPopup()
                                } else if(c.fullScreen) ExpandedFullScreenSearchBar(state=state,inputField={ field(input.modifier(),c.inputWidth,c.filledInput) },modifier=popup.modifier(),
                                    properties=dialogProperties,
                                    collapsedShape=customShape ?: if(c.custom)RoundedCornerShape(12.dp)else (defaultInputShape ?: SearchBarDefaults.inputFieldShape),colors=colors,
                                    windowInsets=fullScreenInsets,
                                    tonalElevation=c.tonalElevation.toFloat().dp,shadowElevation=c.shadowElevation.toFloat().dp) {
                                    Box(results.modifier().fillMaxWidth().height(contentHeight.toFloat().dp).background(Color.Blue))
                                } else if(c.gap) ExpandedDockedSearchBarWithGap(state=state,inputField={ field(input.modifier(),c.inputWidth,c.filledInput) },modifier=popup.modifier(),
                                    properties=popupProperties,
                                    shape=customShape ?: if(c.custom)RoundedCornerShape(12.dp)else SearchBarDefaults.dockedShape,colors=colors,
                                    dropdownShape=if(c.dropdownShape!="none")carouselTestShape(c.dropdownShape)else if(c.custom)RoundedCornerShape(4.dp)else SearchBarDefaults.dockedDropdownShape,
                                    dropdownGapSize=if(c.custom)8.dp else SearchBarDefaults.dockedDropdownGapSize,
                                    dropdownScrimColor=if(c.custom)Color(0x400000FF)else if(c.noScrim)Color.Transparent else SearchBarDefaults.dockedDropdownScrimColor,
                                    tonalElevation=c.tonalElevation.toFloat().dp,shadowElevation=c.shadowElevation.toFloat().dp) {
                                    Box(results.modifier().fillMaxWidth().height(contentHeight.toFloat().dp).background(Color.Blue))
                                } else ExpandedDockedSearchBar(state=state,inputField={ field(input.modifier(),c.inputWidth,c.filledInput) },modifier=popup.modifier(),
                                    properties=popupProperties,
                                    shape=customShape ?: if(c.custom)RoundedCornerShape(12.dp)else SearchBarDefaults.dockedShape,colors=colors,
                                    tonalElevation=c.tonalElevation.toFloat().dp,shadowElevation=c.shadowElevation.toFloat().dp) {
                                    Box(results.modifier().fillMaxWidth().height(contentHeight.toFloat().dp).background(Color.Blue))
                                }
                            }
                        }
                    }
                }; host.frame(-1000); host.frame(0)
                if (c.action == "popup-focus") rootFocus.requestFocus()
                fun sample(id:String) {
                    if(c.appBar) bar.coordinates=state.collapsedCoords
                    val presented=popup.coordinates?.isAttached==true
                    val points=mutableListOf(ProbePoint("state","search-state",null,listOf(
                        number("progress",state.progress.toDouble(),"fraction",definition="search-state.progress"),
                        number("content-progress",state.contentProgress.toDouble(),"fraction",definition="search-state.content-progress"),
                        text("current",state.currentValue.toString(),definition="search-state.current"),
                        text("target",state.targetValue.toString(),definition="search-state.target"),
                        flag("animating",state.isAnimating,definition="search-state.animating"),
                        flag("presented",presented,definition="search-state.presented"))),
                        ProbePoint("bar","collapsed-search-bar","state",if(bar.coordinates?.isAttached==true)bar.geometry()else emptyList()))
                    if(c.appBar) points.add(ProbePoint("app-bar-state","search-app-bar-state","state",listOf(
                        flag("full-screen",state.expandsToFullScreen),
                        flag("search-visible",!state.expandsToFullScreen || state.currentValue==SearchBarValue.Collapsed || state.targetValue==SearchBarValue.Expanded,
                            definition="search.visibility.requested", source="AppBarWithSearch isVisible expression"),
                        number("search-layer-alpha", generateSequence(checkNotNull(bar.coordinates)) { it.parentCoordinates }
                            .filter { parity.field(it,"layer") != null }
                            .fold(1f) { alpha, coord -> alpha * (parity.field(coord,"lastLayerAlpha") as Float) }.toDouble(),
                            "ratio", category="motion", definition="search.visibility.layer-alpha", source="collapsedCoords ancestor layers"))))
                    if(presented) {
                        points.add(ProbePoint("popup","expanded-search-bar","state",popup.geometry()))
                        points.add(ProbePoint("input","input-slot","popup",input.geometry()))
                        if(!c.gap || results.coordinates?.isAttached==true) points.add(ProbePoint("results","results-slot","popup",results.geometry()))
                    }
                    if (c.action == "popup-focus") points += ProbePoint("keyboard", "key-down", null, listOf(
                        number("root", rootKeys.toDouble(), "count"), number("popup", popupKeys.toDouble(), "count")))
                    if (c.action == "outside-consumption")
                        points += ProbePoint("behind","button",null,listOf(number("presses",presses.toDouble(),"count"),
                            number("releases",releases.toDouble(),"count"),number("clicks",clicks.toDouble(),"count")))
                    if (c.action == "outside-wheel") points += ProbePoint("behind","button",null,listOf(number("wheel",wheels.toDouble(),"count")))
                    writer.submit(host.snapshot(id,id,points))
                }
                val frameGrid = FrameGrid(host)
                fun change(time:Long,id:String,action:()->Unit){frameGrid.advanceTo(time);action();writer.record(time,"mutation",id);host.scheduler.runCurrent();host.draw();sample(id)}
                fun at(vararg times:Long){times.forEach{frameGrid.advanceTo(it);host.draw();sample("time-$it")}}
                sample("initial")
                if(c.action=="none")return
                if (c.action == "popup-focus") {
                    fun send(key: Key) {
                        val event = KeyEvent(key, KeyEventType.KeyDown)
                        if (!host.scene.sendKeyEvent(event)) navigation.onKeyEvent(event)
                        host.scene.sendKeyEvent(KeyEvent(key, KeyEventType.KeyUp))
                    }
                    change(1000, "root") { send(Key.A) }
                    change(17000, "enable") { focusable = true; send(Key.A) }
                    change(33000, "popup") { send(Key.A) }
                    change(49000, "disable") { focusable = false; send(Key.A) }
                    change(65000, "root-again") { send(Key.A) }
                    change(81000, "escape") { send(Key.Escape) }
                    at(96000, 800000)
                    return
                }
                if (backLayout != null) {
                    fun step(time: Long, id: String, dispatch: () -> Unit) {
                        frameGrid.advanceTo(time)
                        dispatch()
                        writer.record(time, "mutation", id)
                        host.scheduler.runCurrent()
                        at(time + 15000)
                    }
                    step(1000, "left-start") { backLayout.update(0f, true, 100f) }
                    step(17000, "left-drag") { backLayout.update(.5f, true, 400f) }
                    step(33000, "left-end") { backLayout.update(1f, true, 400f) }
                    step(49000, "cancel") { backLayout.cancel() }
                    step(65000, "right-start") { backLayout.update(0f, false, 400f) }
                    step(81000, "right-drag") { backLayout.update(.7f, false, 220f) }
                    step(97000, "right-end") { backLayout.update(1f, false, 100f) }
                    step(113000, "commit") { backLayout.commit() }
                    at(160000, 224000)
                    return
                }
                if (c.action == "parent-consumption") return
                if (c.action == "safe-drawing") {
                    change(1000, "hide-keyboard") { keyboard = PlatformInsets.Zero }
                    at(16000)
                    change(17000, "change-bars") { bars = PlatformInsets(left=116, top=68, right=180, bottom=124) }
                    at(32000)
                    return
                }
                if (c.action == "system-bars") {
                    change(1000, "disable") { usePlatformInsets = false }
                    at(16000)
                    change(17000, "restore") {
                        bars = PlatformInsets(left=116, top=68, right=180, bottom=124)
                        usePlatformInsets = true
                    }
                    at(32000)
                    return
                }
                if (c.action == "outside-wheel") {
                    val pos = Offset(c.hostWidth-4f, c.hostHeight-4f) * ComposeHost.RenderScale.toFloat()
                    change(1000,"wheel") {
                        host.scene.sendPointerEvent(PointerEventType.Move,pos,timeMillis=host.pointerTimeMs)
                        host.sendWheelPx(pos, Offset(0f,1f))
                    }
                    change(17000,"toggle") { consumeOutside = !c.consumeOutside }
                    at(32000)
                    change(33000,"second-wheel") {
                        host.sendWheelPx(pos, Offset(0f,-1f))
                    }
                    at(64000)
                    return
                }
                if(c.action=="outside-consumption") {
                    val point=Offset(c.hostWidth-4f,c.hostHeight-4f)
                    change(1000,"down"){host.input("move",point);host.input("down",point)}
                    change(17000,"up"){host.input("up",point)}
                    at(32000)
                    if(!c.dismissOnPointerOutside) {
                        change(33000,"toggle-consumption"){consumeOutside=!c.consumeOutside}
                        at(48000)
                        change(65000,"second-down"){host.input("down",point)}
                        change(81000,"second-up"){host.input("up",point)}
                    }
                    at(128000,512000,1024000);return
                }
                if(c.action=="toggle-width") {
                    change(1000,"toggle"){platformWidth=!platformWidth};at(16000);return
                }
                if(c.action=="toggle-clipping") {
                    change(1000,"toggle"){clippingEnabled=!clippingEnabled};at(16000);return
                }
                if(c.action=="restore") {
                    change(1000,"start"){scope.launch{if(c.expanded)state.animateToCollapsed() else state.animateToExpanded()}}
                    at(16000,80000,176000)
                    val spec=tween<Float>(240,easing=LinearEasing)
                    @Suppress("UNCHECKED_CAST")
                    val saver=SearchBarState.Saver(spec,spec) as Saver<SearchBarState,Any>
                    val saverScope=object:SaverScope { override fun canBeSaved(value:Any)=true }
                    restored=with(saver){restore(checkNotNull(saverScope.save(state)))!!}
                    writer.record(176000,"mutation","restore")
                    at(192000,256000)
                    change(257000,"resume"){scope.launch{if(c.expanded)state.animateToExpanded() else state.animateToCollapsed()}}
                    at(272000,368000,544000)
                    return
                }
                if(c.action=="replace-shape" || c.action=="reset-shape") {
                    change(1000,"partial"){scope.launch{state.snapTo(.25f)}};at(16000)
                    change(17000,c.action){shapeKind=if(c.action=="reset-shape")"none" else "percent"};at(32000)
                    change(33000,"half"){scope.launch{state.snapTo(.5f)}};at(48000)
                    change(49000,"reverse"){scope.launch{state.snapTo(.25f)}};at(64000)
                    change(65000,"close"){scope.launch{state.snapTo(0f)}};at(80000)
                    change(81000,"reopen"){scope.launch{state.snapTo(.25f)}};at(96000)
                    return
                }

                if(c.action=="anchor") {
                    change(1000,"move"){x=32;y=48};at(16000)
                    change(17000,"resize-input"){inputWidth=280.0};at(32000);return
                }
                if(c.action=="snap") {
                    listOf(1000L to .02f,17000L to .021f,33000L to .5f,49000L to 1.2f,65000L to -.1f).forEach{(time,value)->
                        change(time,"snap-$time"){scope.launch{state.snapTo(value)}};at(time+15000)
                    };return
                }
                if(c.action in setOf("escape","outside")) {
                    change(1000,c.action) {
                        if(c.action=="escape") {
                            val event=KeyEvent(Key.Escape,KeyEventType.KeyDown)
                            if(!host.scene.sendKeyEvent(event))navigation.onKeyEvent(event)
                        } else {
                            val point=Offset(c.hostWidth-4f,c.hostHeight-4f)
                            host.input("move",point);host.input("down",point)
                        }
                    };at(16000)
                    if(c.gap && c.action=="outside")change(17000,"outside-release"){host.input("up",Offset(c.hostWidth-4f,c.hostHeight-4f))}
                    if(c.enableDismissalAfterAttempt) {
                        change(33000,"enable-dismissal"){dismissOnEscape=true;dismissOnPointerOutside=true};at(48000)
                        change(49000,"retry") {
                            if(c.action=="escape") {
                                val event=KeyEvent(Key.Escape,KeyEventType.KeyDown)
                                if(!host.scene.sendKeyEvent(event))navigation.onKeyEvent(event)
                            } else {
                                val point=Offset(c.hostWidth-4f,c.hostHeight-4f)
                                host.input("up",point);host.input("down",point)
                            }
                        }
                        if(c.gap && c.action=="outside")change(65000,"retry-release"){host.input("up",Offset(c.hostWidth-4f,c.hostHeight-4f))}
                        at(80000,128000,256000,512000,1024000);return
                    }
                    at(32000,64000,128000,256000,512000,1024000);return
                }
                change(1000,"expand"){scope.launch{state.animateToExpanded()}}
                at(16000,32000,64000,96000)
                if(c.action=="reverse")change(97000,"reverse"){scope.launch{state.animateToCollapsed()}}
                if(c.action=="remove-anchor")change(97000,"remove-anchor"){anchor=false}
                if(c.action=="content")change(97000,"grow-results"){contentHeight=700.0}
                at(128000,192000,320000,512000,1024000)
                change(1025000,"collapse"){scope.launch{state.animateToCollapsed()}}
                at(1040000,1088000,1152000,1280000,1536000,2048000)
            } finally {dispatcher.removeInput(navigation)}
        }
    }
    @Composable private fun Marker(modifier:Modifier,width:Double,height:Double,filled:Boolean=false) {
        Box(modifier.width(width.toFloat().dp).height(height.toFloat().dp).background(if(filled)Color(0xFF008000)else Color.Transparent),contentAlignment=Alignment.CenterStart) {
            Box(Modifier.padding(horizontal=16.dp).size(24.dp).background(Color.Magenta))
        }
    }
}

@ParitySuite("search-popup-width")
class SearchPopupWidthCases {
    @ParityScenario("presentation") suspend fun capture(writer:CaptureWriter) = ExpandedSearchBarCases().capture(writer)
}

@ParitySuite("search-popup-clipping")
class SearchPopupClippingCases {
    @ParityScenario("presentation") suspend fun capture(writer:CaptureWriter) = ExpandedSearchBarCases().capture(writer)
}

@ParitySuite("search-bar-gap")
class SearchBarGapCases {
    @ParityScenario("presentation") suspend fun capture(writer:CaptureWriter) = ExpandedSearchBarCases().capture(writer)
}

@ParitySuite("full-screen-search-bar")
class FullScreenSearchBarCases {
    @ParityScenario("presentation") suspend fun capture(writer:CaptureWriter) = ExpandedSearchBarCases().capture(writer)
}

@ParitySuite("contained-search-bar")
class ContainedSearchBarCases {
    @ParityScenario("presentation") suspend fun capture(writer:CaptureWriter) = ExpandedSearchBarCases().capture(writer)
}

@ParitySuite("search-bar-restore")
class SearchBarRestoreCases {
    @ParityScenario("presentation") suspend fun capture(writer:CaptureWriter) = ExpandedSearchBarCases().capture(writer)
}


@ParitySuite("search-popup-pointer")
class SearchPopupPointerCases {
    @ParityScenario("presentation") suspend fun capture(writer: CaptureWriter) = ExpandedSearchBarCases().capture(writer)
}

@ParitySuite("search-popup-wheel")
class SearchPopupWheelCases {
    @ParityScenario("presentation") suspend fun capture(writer: CaptureWriter) = ExpandedSearchBarCases().capture(writer)
}
