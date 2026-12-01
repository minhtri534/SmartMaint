import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../app/theme.dart';
import '../../shared/app_icons.dart';
import '../../core/api_client.dart';
import '../../core/api_error.dart';
import '../../core/format.dart';
import '../../shared/blocks.dart';

/// One turn as the server keeps it: the question and the answer (null when the AI failed).
class ChatMessage {
  ChatMessage.fromJson(Map<String, dynamic> j)
      : question = j['question'] as String,
        answer = j['answer'] as String?,
        sentAt = j['sentAt'] as String;

  ChatMessage.local(this.question)
      : answer = null,
        sentAt = DateTime.now().toUtc().toIso8601String();

  final String question;
  final String? answer;
  final String sentAt;
}

/// GET /api/ai/chat — the caller's latest conversation.
final chatThreadProvider = FutureProvider.autoDispose<ThreadView>((ref) {
  return ref.watch(apiClientProvider).get(
        '/ai/chat',
        parse: (d) => ThreadView(
          (d['conversationId'] as num?)?.toInt(),
          ((d['messages'] ?? const []) as List).cast<Map<String, dynamic>>().map(ChatMessage.fromJson).toList(),
        ),
      );
});

/// The assistant chat (Leader 16/11: every role but Admin). The AI only suggests and only sees what this role may see;
/// nothing here changes data.
class AssistantPage extends ConsumerStatefulWidget {
  const AssistantPage({super.key});

  @override
  ConsumerState<AssistantPage> createState() => _AssistantPageState();
}

class _AssistantPageState extends ConsumerState<AssistantPage> {
  final _input = TextEditingController();
  final _scroll = ScrollController();
  final List<({ChatMessage m, bool failed})> _local = [];
  int? _conversationId;
  bool _sending = false;
  bool _newChat = false;

  @override
  void dispose() {
    _input.dispose();
    _scroll.dispose();
    super.dispose();
  }

  Future<void> _send(ThreadView server) async {
    final text = _input.text.trim();
    if (text.isEmpty || _sending) return;
    _input.clear();
    final pending = ChatMessage.local(text);
    setState(() {
      _sending = true;
      _local.add((m: pending, failed: false));
    });
    _toEnd();
    try {
      final reply = await ref.read(apiClientProvider).post(
            '/ai/chat',
            timeout: const Duration(seconds: 40),
            body: {
              'message': text,
              'conversationId': _newChat ? null : (_conversationId ?? server.conversationId),
              'caseId': null,
              'page': 'mobile',
            },
            parse: (d) => (
              (d['conversationId'] as num?)?.toInt(),
              ChatMessage.fromJson(d['message'] as Map<String, dynamic>),
              d['available'] as bool? ?? false,
            ),
          );
      setState(() {
        _newChat = false;
        _conversationId = reply.$1;
        _local[_local.length - 1] = (m: reply.$2, failed: !reply.$3 || reply.$2.answer == null);
      });
    } on ApiError {
      setState(() => _local[_local.length - 1] = (m: pending, failed: true));
    } finally {
      if (mounted) setState(() => _sending = false);
      _toEnd();
    }
  }

  void _toEnd() => WidgetsBinding.instance.addPostFrameCallback((_) {
        if (_scroll.hasClients) {
          _scroll.animateTo(
            _scroll.position.maxScrollExtent,
            duration: const Duration(milliseconds: 250),
            curve: Curves.easeOut,
          );
        }
      });

  @override
  Widget build(BuildContext context) {
    final thread = ref.watch(chatThreadProvider);
    final colors = context.colors;
    final server = ThreadView(
      _newChat ? null : thread.value?.conversationId,
      _newChat ? const [] : (thread.value?.messages ?? const []),
    );
    final turns = [...server.messages.map((m) => (m: m, failed: m.answer == null)), ..._local];

    return Scaffold(
      appBar: AppBar(
        title: const Text('Assistant'),
        actions: [
          IconButton(
            tooltip: 'New conversation',
            onPressed: _sending
                ? null
                : () => setState(() {
                      _newChat = true;
                      _local.clear();
                      _conversationId = null;
                    }),
            icon: const AppIcon(AppIcons.edit),
          ),
        ],
      ),
      body: Column(
        children: [
          Expanded(
            child: thread.isLoading && thread.value == null
                ? ListView(children: const [LoadingBlock(rows: 2)])
                : ListView(
                    controller: _scroll,
                    padding: const EdgeInsets.fromLTRB(Space.gutter, Space.s, Space.gutter, Space.l),
                    children: [
                      if (thread.hasError && thread.value == null)
                        Text('Could not load the earlier messages.', style: context.text.bodySmall),
                      if (turns.isEmpty)
                        Padding(
                          padding: const EdgeInsets.symmetric(vertical: Space.xl),
                          child: Text(
                            'Ask about your cases, e.g. “Which of my requests are still open?” '
                            'The assistant only suggests and only sees what you can see in the app.',
                            textAlign: TextAlign.center,
                            style: context.text.bodyMedium?.copyWith(color: colors.muted),
                          ),
                        ),
                      for (final t in turns) ...[
                        _Bubble(text: t.m.question, mine: true, at: t.m.sentAt),
                        if (t.m.answer != null)
                          _Bubble(text: t.m.answer!, mine: false)
                        else if (t.failed)
                          _Bubble(text: 'No answer this time (the AI is off or busy). Try again in a moment.', mine: false, muted: true)
                        else
                          const _Typing(),
                      ],
                    ],
                  ),
          ),
          Container(
            decoration: BoxDecoration(color: colors.surface, border: Border(top: BorderSide(color: colors.border))),
            padding: EdgeInsets.fromLTRB(Space.gutter, Space.s, Space.s, Space.s + MediaQuery.paddingOf(context).bottom),
            child: Row(
              children: [
                Expanded(
                  child: TextField(
                    controller: _input,
                    minLines: 1,
                    maxLines: 4,
                    maxLength: 1000,
                    textCapitalization: TextCapitalization.sentences,
                    textInputAction: TextInputAction.send,
                    onSubmitted: (_) => _send(server),
                    decoration: const InputDecoration(hintText: 'Ask the assistant', counterText: ''),
                  ),
                ),
                const SizedBox(width: Space.xs),
                IconButton.filled(
                  tooltip: 'Send',
                  style: IconButton.styleFrom(backgroundColor: colors.accent, foregroundColor: colors.onBrand),
                  onPressed: _sending ? null : () => _send(server),
                  icon: const AppIcon(AppIcons.send),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class ThreadView {
  const ThreadView(this.conversationId, this.messages);
  final int? conversationId;
  final List<ChatMessage> messages;
}

class _Bubble extends StatelessWidget {
  const _Bubble({required this.text, required this.mine, this.at, this.muted = false});
  final String text;
  final bool mine;
  final String? at;
  final bool muted;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return Align(
      alignment: mine ? Alignment.centerRight : Alignment.centerLeft,
      child: Container(
        margin: const EdgeInsets.only(bottom: Space.s),
        constraints: BoxConstraints(maxWidth: MediaQuery.sizeOf(context).width * 0.8),
        padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
        decoration: BoxDecoration(
          color: mine ? c.accent : c.surface,
          border: mine ? null : Border.all(color: c.border),
          borderRadius: BorderRadius.only(
            topLeft: const Radius.circular(18),
            topRight: const Radius.circular(18),
            bottomLeft: Radius.circular(mine ? 18 : 4),
            bottomRight: Radius.circular(mine ? 4 : 18),
          ),
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            SelectableText(
              text,
              style: context.text.bodyMedium?.copyWith(color: mine ? c.onBrand : (muted ? c.muted : c.ink)),
            ),
            if (at != null)
              Text(
                Fmt.time(at),
                style: context.text.labelSmall?.copyWith(color: mine ? c.onBrand.withValues(alpha: 0.8) : null),
              ),
          ],
        ),
      ),
    );
  }
}

class _Typing extends StatelessWidget {
  const _Typing();

  @override
  Widget build(BuildContext context) => Align(
        alignment: Alignment.centerLeft,
        child: Padding(
          padding: const EdgeInsets.only(bottom: Space.s, left: Space.xs),
          child: Text('Thinking…', style: context.text.bodySmall),
        ),
      );
}
