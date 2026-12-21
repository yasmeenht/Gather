/* Original Gather scroll story, organized by scene responsibilities.
 * Scroll progress is a number from 0 to 1. Every scene derives its pose from it,
 * so scrolling backwards rewinds the same animation instead of replaying timers.
 * Coordinate transforms and easing curves remain advanced to preserve the design.
 */
(function initializeHomeStory() {
  'use strict';

  const storyMessages = [['omar', 'so… friday? 👀'], ['rana', 'anywhere but the café again 😭', '😂 3'], ['tarek', '🍕?? 🍔?? 🌮??', '🔥 2', 1], ['omar', 'ok but WHO picks', null, 1], ['me', 'not me. I picked last time 🙃', '💀 4'], ['dana', 'I’m only free <mark class="hl" data-p="0">after 6</mark>'], ['yousef', 'nothing over <mark class="hl" data-p="1">20 JD</mark> pls', '💯 2'], ['dana', 'poll?', '👎 3'], ['rana', 'somewhere <mark class="hl" data-p="2">quiet</mark>, ideally <mark class="hl" data-p="2" data-2="1">outside</mark>', '😮‍💨 2'], ['tarek', '<mark class="hl" data-p="3">nowhere far</mark> pls, no car 😅'], ['gather', 'Okay, I’ve got this ✨']];
  const storyCaptions = [[.0, ''], [.09, 'the group chat · 6:42 PM'], [.29, '…and everyone has a different idea'], [.435, '…then Gather stepped in'], [.52, '4 messages became 4 filters'], [.63, 'Gather found the place that fits'], [.745, 'one tap each. nobody argues.'], [.865, 'plan locked ✓'], [.9, '…and Friday becomes a memory 📸'], [.975, 'now it’s your turn']];
  const peopleById = {
    "me": {
      "id": "me",
      "name": "Lina Haddad",
      "c": 0
    },
    "omar": {
      "id": "omar",
      "name": "Omar Khalil",
      "c": 1
    },
    "rana": {
      "id": "rana",
      "name": "Rana Saeed",
      "c": 4
    },
    "yousef": {
      "id": "yousef",
      "name": "Yousef Amin",
      "c": 2
    },
    "dana": {
      "id": "dana",
      "name": "Dana Fares",
      "c": 3
    },
    "tarek": {
      "id": "tarek",
      "name": "Tarek Nabil",
      "c": 5
    },
    "mariam": {
      "id": "mariam",
      "name": "Mariam Odeh",
      "c": 1
    },
    "sara": {
      "id": "sara",
      "name": "Sara Nimri",
      "c": 3
    },
    "yasmeen": {
      "id": "yasmeen",
      "name": "Yasmeen Tahboub",
      "c": 4
    }
  };
  function queryElement(selector, root = document) {
    return root.querySelector(selector);
  }
  function queryElements(selector, root = document) {
    return [...root.querySelectorAll(selector)];
  }
  function clamp(value, minimum, maximum) {
    return Math.max(minimum, Math.min(maximum, value));
  }
  function getPerson(personId) {
    return peopleById[personId] || {
      id: personId,
      name: personId,
      c: 0
    };
  }
  function renderAvatar(getPerson2, className = '') {
    const initials = getPerson2.name.split(' ').map(word => word[0]).join('').slice(0, 2).toUpperCase();
    return '<span class="av c' + getPerson2.c + ' ' + className + '" title="' + getPerson2.name + '" >' + initials + '</span>';
  }
  function renderIcon(iconName) {
    if (iconName !== 'check') {
      return '';
    }
    return '<svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12.5l4.5 4.5L19 7.5"/></svg>';
  }
  function showConfetti(pieceCount) {
    window.GatherPublic.showConfetti(pieceCount);
  }
  function registerCleanup(cleanup) {
    // Cancel frames and remove listeners when leaving this document.
    window.addEventListener('pagehide', cleanup, {
      once: true
    });
  }
  const storySection = queryElement('#story');
  if (!storySection) {
    return;
  }
  const getStoryElement = id => document.getElementById(id);
  const stickyStage = queryElement('#stick'),
    storyStage = getStoryElement('stg'),
    phoneElement = getStoryElement('phone'),
    chatMessages = getStoryElement('ws'),
    chatViewport = getStoryElement('wb'),
    storyCaption = getStoryElement('wcap'),
    chatStatus = getStoryElement('wst'),
    unreadBadge = getStoryElement('wun'),
    chatLayer = getStoryElement('chatl'),
    gatherLayer = getStoryElement('gui'),
    scanBeam = getStoryElement('scanb'),
    sunElement = queryElement('.sun', storySection),
    headlineElement = getStoryElement('htext'),
    scrollHint = getStoryElement('shint'),
    scrollProgress = getStoryElement('sprog');
  const getSegmentProgress = (progress, appearanceProgress, exitProgress) => clamp((progress - appearanceProgress) / (exitProgress - appearanceProgress), 0, 1);
  const easeSmoothly = interpolationProgress => interpolationProgress * interpolationProgress * (3 - 2 * interpolationProgress),
    easeOut = interpolationProgress => 1 - Math.pow(1 - interpolationProgress, 3),
    interpolate = (appearanceProgress, exitProgress, interpolationProgress) => appearanceProgress + (exitProgress - appearanceProgress) * interpolationProgress;
  const easeWithOvershoot = interpolationProgress => {
    const overshootStrength = 1.70158,
      overshootCoefficient = overshootStrength + 1;
    return 1 + overshootCoefficient * Math.pow(interpolationProgress - 1, 3) + overshootStrength * Math.pow(interpolationProgress - 1, 2);
  };
  let viewportWidth = 0,
    viewportHeight = 0,
    isMobile = false,
    phoneWidth = 300,
    phoneHeight = 600,
    chatFontSize = 12,
    targetProgress = 0,
    currentProgress = 0,
    animationFrameId = 0,
    hasCelebrated = 0,
    captionIndex = -1,
    captionTimer = 0,
    isActive = true;
  const renderCache = {};
  const updateText = (element, key, v) => {
    if (renderCache[key] !== v) {
      renderCache[key] = v;
      element.textContent = v;
    }
  };
  const updateClass = (element, key, filterChip, on) => {
    if (renderCache[key] !== on) {
      renderCache[key] = on;
      element.classList.toggle(filterChip, on);
    }
  };

  /* ---------- build the chat rows ---------- */
  const getMessageSenderName = messageEntry => messageEntry[0] === 'gather' ? 'Gather' : getPerson(messageEntry[0]).name.split(' ')[0];
  const renderMessageAvatar = messageEntry => messageEntry[0] === 'gather' ? '<span class="mark"><i></i><i></i><i></i></span>' : renderAvatar(getPerson(messageEntry[0]), '');
  const firstMessageTime = .085,
    messageTimeStep = .034;
  const chatRows = storyMessages.map((messageEntry, index) => {
    const me = messageEntry[0] === 'me',
      gt = messageEntry[0] === 'gather',
      interpolationProgress = gt ? .44 : firstMessageTime + index * messageTimeStep,
      d = gt ? .026 : .016;
    const element = document.createElement('div');
    element.className = 'mrow' + (me ? ' me' : '') + (gt ? ' g' : '');
    element.innerHTML = (me ? '' : renderMessageAvatar(messageEntry)) + `<div class="bb${messageEntry[2] ? ' rxd' : ''}"><b>${getMessageSenderName(messageEntry)}</b>${messageEntry[1]}${messageEntry[2] ? `<span class="rx">${messageEntry[2]}</span>` : ''}</div>`;
    chatMessages.appendChild(element);
    let ty = null;
    if (!me) {
      ty = document.createElement('div');
      ty.className = 'mrow typ' + (gt ? ' g' : '');
      ty.innerHTML = renderMessageAvatar(messageEntry) + '<div class="bb"><i></i><i></i><i></i></div>';
      chatMessages.appendChild(ty);
    }
    return {
      m: messageEntry,
      el: element,
      ty,
      t: interpolationProgress,
      d,
      h: 0,
      hot: !!messageEntry[3],
      rx: queryElement('.rx', element),
      me,
      gt
    };
  });
  const highlightedMessages = queryElements('mark.hl', chatMessages).map((element, key) => ({
    el: element,
    k: key,
    pill: +element.dataset.p,
    mini: !!element.dataset['2'],
    lx: 0,
    ly: 0
  }));
  const gatherChatRow = chatRows[chatRows.length - 1];

  /* ---------- floating cards (anchored beside the phone) ---------- */
  const floatingCards = [['f-cafe', 'L', 0, .119, 210, 86], ['f-act', 'R', 0, .153, 168, 128], ['f-cal', 'R', 1, .255, 138, 112], ['f-bud', 'L', 1, .289, 150, 46], ['f-poll', 'L', 2, .323, 178, 100], ['f-quiet', 'R', 2, .357, 190, 46]].map(appearanceProgress => ({
    el: getStoryElement(appearanceProgress[0]),
    side: appearanceProgress[1],
    row: appearanceProgress[2],
    t: appearanceProgress[3],
    w: appearanceProgress[4],
    h: appearanceProgress[5],
    x: 0,
    y: 0
  }));
  const ambientPolaroids = [getStoryElement('a-hike'), getStoryElement('a-mezze')];

  /* ---------- filters the chat turns into: one chip per highlight ---------- */
  const filterLabels = ['FRI AFTER 6', 'UP TO 20 JD', 'QUIET + OUTDOOR', 'NEARBY'];
  const filterChips = highlightedMessages.map(highlight => {
    const element = document.createElement('div');
    element.className = 'cv2 cons chip2' + (highlight.mini ? ' mini' : '');
    element.innerHTML = highlight.mini ? 'OUTSIDE' : filterLabels[highlight.pill] + '<i>' + renderIcon('check') + '</i>';
    element.style.opacity = 0;
    storyStage.appendChild(element);
    return {
      el: element,
      mk: highlight,
      w: 0,
      h: 0,
      sx: 0,
      sy: 0
    };
  });
  const primaryFilterChips = filterChips.filter(filterChip => !filterChip.mk.mini);

  /* ---------- board (right side result scene) ---------- */
  const boardElements = {
    badge: getStoryElement('b-badge'),
    join: getStoryElement('b-join'),
    vote: getStoryElement('b-vote'),
    hike: getStoryElement('b-hike'),
    mezze: getStoryElement('b-mezze'),
    bowl: getStoryElement('b-bowl'),
    wadi: getStoryElement('b-wadi'),
    cta: getStoryElement('b-cta')
  };
  const stamp = getStoryElement('b-stamp');
  const boardEntranceTimes = {
    badge: [.675, .715],
    join: [.735, .762],
    vote: [.762, .785],
    hike: [.89, .915],
    bowl: [.91, .935],
    mezze: [.93, .955],
    wadi: [.945, .97],
    cta: [.965, .99]
  };
  const boardExitTimes = {
    vote: [.845, .865]
  }; /* vote box leaves as the stamp lands */
  const boardLayout = {
    x0: 0,
    y0: 0,
    bs: 1,
    pos: {},
    slot: []
  };

  /* ---------- measuring ---------- */
  function measureStory() {
    viewportWidth = stickyStage.clientWidth;
    viewportHeight = stickyStage.clientHeight;
    isMobile = viewportWidth <= 980;
    storySection.classList.toggle('mob', isMobile);
    phoneWidth = isMobile ? Math.min(viewportWidth * .62, 300, viewportHeight * .7 * .486) : Math.min((viewportHeight - 236) * .486, 380);
    phoneHeight = phoneWidth / .486;
    phoneElement.style.setProperty('--pw', phoneWidth + 'px');
    phoneElement.style.setProperty('--ph', phoneHeight + 'px');
    chatFontSize = phoneWidth * .0385;
    const gap = chatFontSize * .7,
      chatHeight = chatViewport.clientHeight,
      bottomPadding = chatFontSize * 1;
    chatRows.forEach(chatRow => {
      chatRow.h = chatRow.el.offsetHeight;
      if (chatRow.ty) {
        chatRow.ty.style.setProperty('--h', chatRow.ty.offsetHeight + 'px');
      }
    });
    chatLayout.gap = gap;
    chatLayout.bh = chatHeight;
    chatLayout.padB = bottomPadding;
    let chatOffsetX = 0,
      chatOffsetY = 0,
      currentElement = chatViewport;
    while (currentElement && currentElement !== phoneElement) {
      chatOffsetX += currentElement.offsetLeft;
      chatOffsetY += currentElement.offsetTop;
      currentElement = currentElement.offsetParent;
    }
    const total = chatRows.reduce((appearanceProgress, chatRow) => appearanceProgress + chatRow.h + gap, 0),
      base = chatHeight - bottomPadding + gap - total;
    let y = 0;
    const tops = [];
    chatRows.forEach(chatRow => {
      tops.push(base + y);
      y += chatRow.h + gap;
    });
    highlightedMessages.forEach(highlight => {
      const row = highlight.el.closest('.mrow'),
        rowIndex = chatRows.findIndex(chatRow => chatRow.el === row);
      let horizontalOffset = 0,
        verticalOffset = 0,
        currentElement2 = highlight.el;
      while (currentElement2 && currentElement2 !== row) {
        horizontalOffset += currentElement2.offsetLeft;
        verticalOffset += currentElement2.offsetTop;
        currentElement2 = currentElement2.offsetParent;
      }
      highlight.lx = chatOffsetX + row.offsetLeft + horizontalOffset + highlight.el.offsetWidth / 2;
      highlight.ly = chatOffsetY + tops[rowIndex] + verticalOffset + highlight.el.offsetHeight / 2;
    });
    measureFloatingCards();
    measureResultBoard();
    measureChipSlots();
  }
  function measureFloatingCards() {
    const centerX = viewportWidth / 2,
      horizontalGap = isMobile ? 5 : 34,
      centerY = viewportHeight / 2;
    floatingCards.forEach(floatingCard => {
      const w = isMobile ? 64 : floatingCard.w,
        h = isMobile ? 64 : floatingCard.h;
      floatingCard.cw = w;
      floatingCard.ch = h;
      floatingCard.x = floatingCard.side === 'L' ? centerX - phoneWidth * .515 - horizontalGap - w / 2 : centerX + phoneWidth * .515 + horizontalGap + w / 2;
      floatingCard.y = centerY + (floatingCard.row - 1) * phoneHeight * (isMobile ? .27 : .29) + (floatingCard.side === 'L' ? -phoneHeight * .03 : phoneHeight * .02);
    });
  }
  function measureResultBoard() {
    if (isMobile) {
      boardLayout.bs = Math.min(1, (viewportWidth - 24) / 360);
      boardLayout.x0 = (viewportWidth - 360 * boardLayout.bs) / 2;
      boardLayout.y0 = viewportHeight - 300 * boardLayout.bs - 66;
    } else {
      boardLayout.bs = Math.min(1, (viewportHeight - 210) / 640, viewportWidth * .45 / 600);
      boardLayout.x0 = viewportWidth * .52 + (viewportWidth * .44 - 600 * boardLayout.bs) / 2;
      boardLayout.y0 = (viewportHeight - 640 * boardLayout.bs) / 2 + 12;
    }
    boardLayout.pos = isMobile ? {
      badge: [6, 92, 0],
      vote: [122, 92, 0],
      cta: [6, 214, 0]
    } : {
      badge: [440, 205, 10],
      join: [20, 30, 0],
      vote: [20, 100, 0],
      hike: [6, 262, -8],
      mezze: [206, 312, 5],
      bowl: [412, 270, -6],
      wadi: [20, 505, 0],
      cta: [320, 548, 0]
    };
    filterChips.forEach(filterChip => {
      filterChip.w = filterChip.el.offsetWidth;
      filterChip.h = filterChip.el.offsetHeight;
    });
  }
  function measureChipSlots() {
    const visibleChips = primaryFilterChips,
      chipSlots = [];
    if (isMobile) {
      const firstRowWidth = visibleChips[0].w + visibleChips[1].w + 8,
        secondRowWidth = visibleChips[2].w + visibleChips[3].w + 8;
      chipSlots[0] = [180 - firstRowWidth / 2 + visibleChips[0].w / 2, 17];
      chipSlots[1] = [180 - firstRowWidth / 2 + visibleChips[0].w + 8 + visibleChips[1].w / 2, 17];
      chipSlots[2] = [180 - secondRowWidth / 2 + visibleChips[2].w / 2, 59];
      chipSlots[3] = [180 - secondRowWidth / 2 + visibleChips[2].w + 8 + visibleChips[3].w / 2, 59];
    } else {
      const rowMargins = [0, 22, 0, 14];
      visibleChips.forEach((filterChip, index) => {
        chipSlots[index] = [600 - rowMargins[index] - filterChip.w / 2, 10 + index * 43 + 17];
      });
    }
    boardLayout.slot = chipSlots;
  }
  const chatLayout = {
    gap: 0,
    bh: 0,
    padB: 0
  };

  /* ---------- phone pose over progress ---------- */
  function createPhoneKeyframes() {
    if (isMobile) {
      const s3 = clamp((boardLayout.y0 - 130) / phoneHeight, .5, .8),
        y3 = 114 + phoneHeight * s3 / 2;
      return [[0, viewportWidth / 2, viewportHeight * .945 + phoneHeight / 2, 1, -4], [.085, viewportWidth / 2, viewportHeight * .53, 1, 0], [.6, viewportWidth / 2, viewportHeight * .53, 1.02, 0], [.72, viewportWidth / 2, y3, s3, 0], [1, viewportWidth / 2, y3, s3, 0]];
    }
    return [[0, viewportWidth * .745, viewportHeight / 2, 1, -4], [.085, viewportWidth / 2, viewportHeight / 2, 1, 0], [.46, viewportWidth / 2, viewportHeight / 2, 1, 0], [.6, viewportWidth / 2, viewportHeight / 2, 1.03, 0], [.72, viewportWidth * .325, viewportHeight / 2, .97, -4], [1, viewportWidth * .325, viewportHeight / 2, .97, -3]];
  }
  let phoneKeyframes = [];
  function getPhonePose(progress) {
    let index = 0;
    while (index < phoneKeyframes.length - 2 && progress > phoneKeyframes[index + 1][0]) index++;
    const fromKeyframe = phoneKeyframes[index],
      toKeyframe = phoneKeyframes[index + 1],
      interpolationProgress = easeSmoothly(getSegmentProgress(progress, fromKeyframe[0], toKeyframe[0]));
    return {
      x: interpolate(fromKeyframe[1], toKeyframe[1], interpolationProgress),
      y: interpolate(fromKeyframe[2], toKeyframe[2], interpolationProgress),
      s: interpolate(fromKeyframe[3], toKeyframe[3], interpolationProgress),
      r: interpolate(fromKeyframe[4], toKeyframe[4], interpolationProgress)
    };
  }
  const getScreenPosition = (phonePose, localX, localY) => {
    const rotationRadians = phonePose.r * Math.PI / 180,
      cosine = Math.cos(rotationRadians),
      sine = Math.sin(rotationRadians),
      horizontalOffset = (localX - phoneWidth / 2) * phonePose.s,
      verticalOffset = (localY - phoneHeight / 2) * phonePose.s;
    return [phonePose.x + horizontalOffset * cosine - verticalOffset * sine, phonePose.y + horizontalOffset * sine + verticalOffset * cosine];
  };
  const positionStoryElement = (element, x, y, rotation, scale, opacity) => {
    element.style.transform = `translate3d(${x.toFixed(1)}px,${y.toFixed(1)}px,0) rotate(${rotation.toFixed(2)}deg) scale(${scale.toFixed(3)})`;
    element.style.opacity = opacity.toFixed(3);
    element.style.visibility = opacity < .004 ? 'hidden' : 'visible';
  };

  /* ---------- one-shot celebrations (forward only) ---------- */
  const createStorySparks = (centerX, centerY) => {
    const cols = ['#FFE17A', '#8CE7C0', '#fff', '#C9C2FF'];
    for (let index = 0; index < 10; index++) {
      const currentElement = document.createElement('i');
      currentElement.className = 'spk';
      currentElement.textContent = '✦';
      currentElement.style.color = cols[index % 4];
      currentElement.style.left = '0';
      currentElement.style.top = '0';
      storyStage.appendChild(currentElement);
      const appearanceProgress = index / 10 * Math.PI * 2 + Math.random() * .5,
        d = 70 + Math.random() * 70,
        sz = .7 + Math.random() * .9;
      currentElement.animate([{
        transform: `translate(${centerX - 9}px,${centerY - 9}px) scale(0)`,
        opacity: 1
      }, {
        transform: `translate(${centerX - 9 + Math.cos(appearanceProgress) * d * .6}px,${centerY - 9 + Math.sin(appearanceProgress) * d * .6}px) scale(${sz})`,
        opacity: 1,
        offset: .45
      }, {
        transform: `translate(${centerX - 9 + Math.cos(appearanceProgress) * d}px,${centerY - 9 + Math.sin(appearanceProgress) * d + 14}px) scale(0) rotate(160deg)`,
        opacity: 0
      }], {
        duration: 800 + Math.random() * 300,
        easing: 'cubic-bezier(.2,.7,.3,1)'
      }).onfinish = () => currentElement.remove();
    }
  };

  /* ---------- caption ---------- */
  function updateStoryCaption(progress) {
    let index = 0;
    storyCaptions.forEach((filterChip, key) => {
      if (progress >= filterChip[0]) {
        index = key;
      }
    });
    if (index === captionIndex) {
      return;
    }
    captionIndex = index;
    clearTimeout(captionTimer);
    storyCaption.classList.add('cx');
    captionTimer = setTimeout(() => {
      const interpolationProgress = storyCaptions[index][1];
      storyCaption.textContent = interpolationProgress;
      storyCaption.classList.toggle('vis', !!interpolationProgress);
      storyCaption.classList.remove('cx');
    }, 230);
  }

  /* =========================== render(p) =========================== */
  function renderStoryFrame(progress) {
    const phonePose = getPhonePose(progress);
    renderPhoneAndHeadline(progress, phonePose);
    renderChatTimeline(progress);
    renderFloatingCards(progress);
    renderFlyingFilters(progress, phonePose);
    renderBoardEntrance(progress);
    renderGroupResults(progress);
    renderLockedPlan(progress, phonePose);
    positionStoryCaption(progress);
  }
  function renderPhoneAndHeadline(progress, phonePose) {
    let phoneRotation = phonePose.r + (progress > .085 && progress < .6 ? Math.sin(progress * 70) * .5 : 0);
    chatRows.forEach(chatRow => {
      if (chatRow.hot && progress > chatRow.t && progress < chatRow.t + .03) {
        const progressOffset = progress - chatRow.t;
        phoneRotation += Math.exp(-progressOffset * 140) * Math.sin(progressOffset * 1100) * 1.4;
      }
    });
    positionStoryElement(phoneElement, phonePose.x - phoneWidth / 2, phonePose.y - phoneHeight / 2, phoneRotation, phonePose.s, 1);
    const centerY = viewportHeight - (isMobile ? 0 : 0);
    const sunSize = Math.min(Math.max(viewportWidth, viewportHeight) * .62, 820),
      sunCenterX = interpolate(viewportWidth * .5, phonePose.x, .7),
      sunCenterY = isMobile ? interpolate(viewportHeight * 1.04, viewportHeight * .53, easeSmoothly(getSegmentProgress(progress, 0, .09))) : viewportHeight * .5;
    sunElement.style.width = sunElement.style.height = sunSize + 'px';
    sunElement.style.transform = `translate3d(${(sunCenterX - sunSize / 2).toFixed(1)}px,${(sunCenterY - sunSize / 2).toFixed(1)}px,0) scale(${(1 + progress * .28).toFixed(3)})`;
    const headlineProgress = easeSmoothly(getSegmentProgress(progress, 0, .06));
    headlineElement.style.opacity = (1 - headlineProgress).toFixed(3);
    headlineElement.style.transform = isMobile ? `translate3d(0,${-headlineProgress * 70}px,0)` : `translate3d(${-headlineProgress * 70}px,0,0)`;
    headlineElement.style.visibility = headlineProgress >= .999 ? 'hidden' : 'visible';
    headlineElement.style.pointerEvents = headlineProgress > .4 ? 'none' : '';
    scrollHint.style.opacity = (1 - getSegmentProgress(progress, 0, .035)).toFixed(3);
    // Q5: on phones the Skip button appears once the hero text has moved away (it would cover the note).
    storySection.classList.toggle('story-on', headlineProgress > .5);
    scrollProgress.style.setProperty('--pp', progress.toFixed(4));
    ambientPolaroids.forEach((element, index) => {
      const opacity = isMobile ? 0 : 1 - easeSmoothly(getSegmentProgress(progress, .0, .07));
      const ambientX = viewportWidth * (index ? .545 : .53),
        ambientY = viewportHeight * (index ? .74 : .22);
      positionStoryElement(element, ambientX - 70 + (index ? -1 : -1) * easeSmoothly(getSegmentProgress(progress, 0, .07)) * 40, ambientY - 80, index ? 5 : -8, 1 - .2 * easeSmoothly(getSegmentProgress(progress, 0, .07)), opacity);
    });
  }
  function renderChatTimeline(progress) {
    let total = 0;
    const rowVisibility = chatRows.map(chatRow => {
      const visibilityProgress = easeSmoothly(getSegmentProgress(progress, chatRow.t - chatRow.d, chatRow.t - chatRow.d + .01));
      total += visibilityProgress * (chatRow.h + chatLayout.gap);
      return visibilityProgress;
    });
    const base = chatLayout.bh - chatLayout.padB + chatLayout.gap - total;
    let y = 0,
      visibleMessages = 0,
      typingRow = null;
    chatRows.forEach((chatRow, index) => {
      const visibilityProgress = rowVisibility[index],
        messageEase = easeWithOvershoot(getSegmentProgress(progress, chatRow.t, chatRow.t + .014)),
        top = base + y;
      y += visibilityProgress * (chatRow.h + chatLayout.gap);
      const messageOpacity = getSegmentProgress(progress, chatRow.t, chatRow.t + .006);
      chatRow.el.style.opacity = messageOpacity.toFixed(3);
      chatRow.el.style.transform = `translate3d(0,${top + (1 - messageEase) * 14}px,0) scale(${(.82 + .18 * messageEase).toFixed(3)})`;
      if (chatRow.ty) {
        const typingOpacity = visibilityProgress * (1 - getSegmentProgress(progress, chatRow.t, chatRow.t + .006));
        chatRow.ty.style.opacity = typingOpacity.toFixed(3);
        chatRow.ty.style.transform = `translate3d(0,${top}px,0)`;
        if (typingOpacity > .3) {
          typingRow = chatRow;
        }
      }
      if (chatRow.rx) {
        const progressOffset = getSegmentProgress(progress, chatRow.t + .012, chatRow.t + .024);
        chatRow.rx.style.opacity = progressOffset.toFixed(3);
        chatRow.rx.style.transform = `scale(${(.4 + .6 * easeWithOvershoot(progressOffset)).toFixed(3)})`;
      }
      if (!chatRow.gt && progress >= chatRow.t) {
        visibleMessages++;
      }
      chatRow.top = top;
    });
    updateClass(chatLayer, 'gv', 'gv', progress >= .44);
    const done = progress >= .545;
    updateText(unreadBadge, 'un', done ? '✓' : String(visibleMessages * 3));
    updateClass(unreadBadge, 'unok', 'ok', done);
    updateText(chatStatus, 'st', typingRow ? getMessageSenderName(typingRow.m) + ' is typing…' : progress >= .44 && !done ? 'Gather is on it' : done ? 'all caught up ✓' : '6 friends');
    chatMessages.style.opacity = (1 - .5 * easeSmoothly(getSegmentProgress(progress, .54, .6))).toFixed(3);
    highlightedMessages.forEach((highlight, index) => highlight.el.style.setProperty('--hl', easeSmoothly(getSegmentProgress(progress, .46 + index * .01, .46 + index * .01 + .028)).toFixed(3)));
    const scanProgress = getSegmentProgress(progress, .46, .51);
    scanBeam.style.opacity = Math.sin(scanProgress * Math.PI).toFixed(3);
    scanBeam.style.transform = `translate3d(0,${interpolate(-60, chatLayout.bh * 1.1, scanProgress).toFixed(1)}px,0)`;
    chatLayer.style.opacity = (1 - easeSmoothly(getSegmentProgress(progress, .615, .665))).toFixed(3);
    gatherLayer.style.opacity = easeSmoothly(getSegmentProgress(progress, .63, .685)).toFixed(3);
  }
  function renderFloatingCards(progress) {
    floatingCards.forEach((floatingCard, index) => {
      const appearanceProgress = getSegmentProgress(progress, floatingCard.t, floatingCard.t + .026),
        exitProgress = easeSmoothly(getSegmentProgress(progress, .47, .52)),
        appearanceEase = easeWithOvershoot(appearanceProgress),
        L = floatingCard.side === 'L',
        dir = L ? -1 : 1;
      const opacity = Math.min(1, appearanceProgress * 3) * (1 - exitProgress);
      let x = floatingCard.x + dir * (1 - appearanceEase) * 60,
        yy = floatingCard.y + (1 - appearanceEase) * 28,
        scale = (.55 + .45 * appearanceEase) * (1 - .75 * exitProgress);
      x = interpolate(x, viewportWidth / 2, exitProgress * .8);
      yy = interpolate(yy, viewportHeight / 2, exitProgress * .8);
      positionStoryElement(floatingCard.el, x - floatingCard.cw / 2, yy - floatingCard.ch / 2, dir * (1 - appearanceProgress) * 8 + (L ? -2.5 : 2.5) * (1 - exitProgress), scale, opacity);
    });
  }
  function renderFlyingFilters(progress, phonePose) {
    filterChips.forEach((filterChip, key) => {
      const chipStartProgress = .5 + key * .016,
        appearanceProgress = getSegmentProgress(progress, chipStartProgress, chipStartProgress + .055),
        interpolationProgress = easeSmoothly(appearanceProgress);
      const slot = boardLayout.slot[primaryFilterChips.indexOf(filterChip.mk.mini ? primaryFilterChips[filterChip.mk.pill] : filterChip)];
      const startPosition = getScreenPosition(phonePose, filterChip.mk.lx, filterChip.mk.ly),
        destinationX = boardLayout.x0 + slot[0] * boardLayout.bs,
        destinationY = boardLayout.y0 + slot[1] * boardLayout.bs;
      const curveMidpointX = (startPosition[0] + destinationX) / 2,
        curveMidpointY = Math.min(startPosition[1], destinationY) - 90,
        remainingProgress = 1 - interpolationProgress;
      const x = remainingProgress * remainingProgress * startPosition[0] + 2 * remainingProgress * interpolationProgress * curveMidpointX + interpolationProgress * interpolationProgress * destinationX,
        yy = remainingProgress * remainingProgress * startPosition[1] + 2 * remainingProgress * interpolationProgress * curveMidpointY + interpolationProgress * interpolationProgress * destinationY;
      const scale = interpolate(.45, boardLayout.bs, interpolationProgress) * (1 + .14 * Math.sin(Math.PI * interpolationProgress)),
        rotation = interpolate(-8, 0, interpolationProgress) + Math.sin(Math.PI * interpolationProgress) * 5;
      let opacity = Math.min(1, appearanceProgress * 8);
      if (filterChip.mk.mini) {
        opacity *= 1 - getSegmentProgress(interpolationProgress, .78, 1);
      }
      const greenChannel = Math.round(interpolate(225, 255, interpolationProgress * interpolationProgress)),
        blueChannel = Math.round(interpolate(122, 255, interpolationProgress * interpolationProgress));
      filterChip.el.style.background = `rgb(255,${greenChannel},${blueChannel})`;
      const checkIcon = queryElement('i', filterChip.el);
      if (checkIcon) {
        checkIcon.style.transform = `scale(${easeWithOvershoot(getSegmentProgress(interpolationProgress, .82, 1)).toFixed(3)})`;
      }
      positionStoryElement(filterChip.el, x - filterChip.w / 2, yy - filterChip.h / 2, rotation, scale, opacity);
    });
  }
  function renderBoardEntrance(progress) {
    const getBoardPosition = (key, w, h) => {
      const progressOffset = boardLayout.pos[key];
      return [boardLayout.x0 + progressOffset[0] * boardLayout.bs, boardLayout.y0 + progressOffset[1] * boardLayout.bs, progressOffset[2]];
    };
    Object.keys(boardElements).forEach(key => {
      const progressOffset = boardLayout.pos[key],
        element = boardElements[key];
      if (!progressOffset) {
        element.style.visibility = 'hidden';
        return;
      }
      const interpolationProgress = boardEntranceTimes[key],
        appearanceProgress = getSegmentProgress(progress, interpolationProgress[0], interpolationProgress[1]),
        appearanceEase = easeWithOvershoot(appearanceProgress),
        out = boardExitTimes[key] ? easeSmoothly(getSegmentProgress(progress, boardExitTimes[key][0], boardExitTimes[key][1])) : 0;
      const verticalOffset = key === 'hike' || key === 'bowl' || key === 'mezze' ? -70 : key === 'wadi' || key === 'cta' ? 40 : 0,
        horizontalOffset = key === 'badge' || key === 'vote' ? 50 : key === 'join' ? -50 : 0;
      positionStoryElement(element, boardLayout.x0 + progressOffset[0] * boardLayout.bs + horizontalOffset * (1 - appearanceEase), boardLayout.y0 + progressOffset[1] * boardLayout.bs + verticalOffset * (1 - appearanceEase) - out * 14, progressOffset[2] * (.4 + .6 * appearanceEase) || 0, boardLayout.bs * (.6 + .4 * appearanceEase) * (1 - .1 * out), Math.min(1, appearanceProgress * 3) * (1 - out));
    });
  }
  function renderGroupResults(progress) {
    updateText(getStoryElement('mb'), 'mb', Math.round(94 * easeOut(getSegmentProgress(progress, .68, .72))) + '%');
    const joinedCount = Math.ceil(getSegmentProgress(progress, .737, .764) * 6 - .001);
    updateText(getStoryElement('jn'), 'jn', joinedCount <= 0 ? '0 joined' : joinedCount + (joinedCount === 1 ? ' friend joined' : ' friends joined'));
    const voteProgress = getSegmentProgress(progress, .77, .835),
      voteCount = Math.min(6, Math.floor(voteProgress * 6.001));
    updateText(getStoryElement('vc'), 'vc', String(voteCount));
    getStoryElement('vbar').style.width = (voteProgress * 100).toFixed(1) + '%';
    updateText(getStoryElement('gvc'), 'gvc', String(voteCount));
    getStoryElement('gvb').style.setProperty('--v', voteProgress.toFixed(3));
    queryElements('#vav .av,#gav .av').forEach((appearanceProgress, index) => {
      const on = index % 6 < voteCount;
      if (appearanceProgress._on !== on) {
        appearanceProgress._on = on;
        appearanceProgress.classList.toggle('pend', !on);
        const interpolationProgress = queryElement('.atk', appearanceProgress);
        if (on && !interpolationProgress) {
          appearanceProgress.insertAdjacentHTML('beforeend', '<span class="atk">' + renderIcon('check') + '</span>');
        }
        if (!on && interpolationProgress) {
          interpolationProgress.remove();
        }
        if (on) {
          appearanceProgress.animate([{
            scale: 1
          }, {
            scale: 1.3
          }, {
            scale: 1
          }], {
            duration: 380,
            easing: 'cubic-bezier(.3,1.5,.5,1)'
          });
        }
      }
    });
    queryElements('.bd.join .av').forEach((appearanceProgress, index) => {
      appearanceProgress.style.opacity = index < joinedCount ? 1 : .25;
      appearanceProgress.style.scale = index < joinedCount ? 1 : .7;
    });
    updateClass(getStoryElement('glock'), 'gl', 'ok', progress >= .86);
    updateText(getStoryElement('glt'), 'glt', progress >= .86 ? 'Plan locked ✓' : 'Lock the plan');
  }
  function renderLockedPlan(progress, phonePose) {
    const stampProgress = getSegmentProgress(progress, .86, .885),
      stampOpacity = Math.min(1, stampProgress * 4);
    if (stampOpacity > 0) {
      const stampPosition = getScreenPosition(phonePose, phoneWidth * .5, phoneHeight * .4),
        scale = interpolate(2.4, 1, easeOut(stampProgress)) * (isMobile ? .78 : 1) * Math.max(.8, phonePose.s),
        rotation = interpolate(-16, -8, easeOut(stampProgress));
      const w = stamp.offsetWidth,
        h = stamp.offsetHeight;
      positionStoryElement(stamp, stampPosition[0] - w / 2, stampPosition[1] - h / 2, rotation, scale, stampOpacity);
    } else {
      stamp.style.opacity = 0;
      stamp.style.visibility = 'hidden';
    }
    const stampRingProgress = getSegmentProgress(progress, .875, .93);
    stamp.style.setProperty('--ro', (stampProgress >= 1 ? (1 - stampRingProgress) * .9 : 0).toFixed(3));
    stamp.style.setProperty('--rs', (1 + stampRingProgress * .5).toFixed(3));
    if (progress >= .865 && !hasCelebrated) {
      hasCelebrated = 1;
      const stampPosition = getScreenPosition(phonePose, phoneWidth * .5, phoneHeight * .4);
      showConfetti(46);
      createStorySparks(stampPosition[0], stampPosition[1]);
      storySection.classList.add('lp');
      setTimeout(() => storySection.classList.remove('lp'), 950);
    }
    if (progress < .85) {
      hasCelebrated = 0;
    }
  }
  function positionStoryCaption(progress) {
    storyCaption.style.top = (isMobile ? 72 : viewportHeight - 106) + 'px';
    updateStoryCaption(progress);
  }

  /* ---------- scroll plumbing (smoothed so it feels like silk) ---------- */
  const getScrollProgress = () => {
    const bounds = storySection.getBoundingClientRect(),
      span = bounds.height - innerHeight;
    return span > 0 ? clamp(-bounds.top / span, 0, 1) : 0;
  };
  const prefersReducedMotion = matchMedia('(prefers-reduced-motion:reduce)').matches;
  const updateScrollAnimation = () => {
    if (!isActive) {
      return;
    }
    const d = targetProgress - currentProgress;
    if (Math.abs(d) < .00012) {
      currentProgress = targetProgress;
      renderStoryFrame(currentProgress);
      animationFrameId = 0;
      return;
    }
    currentProgress += d * (prefersReducedMotion ? 1 : .13);
    renderStoryFrame(currentProgress);
    animationFrameId = requestAnimationFrame(updateScrollAnimation);
  };
  const handleStoryScroll = () => {
    targetProgress = getScrollProgress();
    if (!animationFrameId) {
      animationFrameId = requestAnimationFrame(updateScrollAnimation);
    }
  };
  const updateStoryLayout = () => {
    measureStory();
    storySection.style.setProperty('--sh', isMobile ? '700vh' : '760vh');
    phoneKeyframes = createPhoneKeyframes();
    currentProgress = targetProgress = getScrollProgress();
    renderStoryFrame(currentProgress);
  };
  addEventListener('scroll', handleStoryScroll, {
    passive: true
  });
  addEventListener('resize', updateStoryLayout);
  registerCleanup(() => {
    isActive = false;
    cancelAnimationFrame(animationFrameId);
    clearTimeout(captionTimer);
    removeEventListener('scroll', handleStoryScroll);
    removeEventListener('resize', updateStoryLayout);
  });
  updateStoryLayout();
  if (document.fonts && document.fonts.ready) {
    document.fonts.ready.then(() => {
      if (isActive) {
        updateStoryLayout();
      }
    });
  }
  setTimeout(() => {
    if (isActive) {
      updateStoryLayout();
    }
  }, 400);
})();

