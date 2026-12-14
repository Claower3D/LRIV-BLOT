// Package mail отправляет письма через SMTP. Без настроек SMTP письма
// не отправляются, а пишутся в лог (удобно для локальной разработки).
package mail

import (
	"crypto/tls"
	"fmt"
	"log/slog"
	"mime"
	"net"
	"net/smtp"
	"strings"
	"time"
)

type Sender struct {
	Host, Port, User, Pass, From string
}

func (s *Sender) Configured() bool { return s != nil && s.Host != "" && s.From != "" }

func (s *Sender) Send(to, subject, text string) error {
	if !s.Configured() {
		slog.Info("mail not configured — email logged instead of sent", "to", to, "subject", subject, "body", text)
		return nil
	}
	msg := strings.Join([]string{
		"From: " + s.From,
		"To: " + to,
		"Subject: " + mime.QEncoding.Encode("utf-8", subject),
		"MIME-Version: 1.0",
		"Content-Type: text/plain; charset=utf-8",
		"Content-Transfer-Encoding: 8bit",
		"Date: " + time.Now().Format(time.RFC1123Z),
		"", text,
	}, "\r\n")

	addr := net.JoinHostPort(s.Host, s.Port)
	var auth smtp.Auth
	if s.User != "" {
		auth = smtp.PlainAuth("", s.User, s.Pass, s.Host)
	}
	if s.Port == "465" { // SMTPS: TLS с самого начала
		conn, err := tls.Dial("tcp", addr, &tls.Config{ServerName: s.Host})
		if err != nil {
			return err
		}
		c, err := smtp.NewClient(conn, s.Host)
		if err != nil {
			return err
		}
		defer c.Close()
		if auth != nil {
			if err := c.Auth(auth); err != nil {
				return err
			}
		}
		if err := c.Mail(envelope(s.From)); err != nil {
			return err
		}
		if err := c.Rcpt(to); err != nil {
			return err
		}
		w, err := c.Data()
		if err != nil {
			return err
		}
		if _, err := w.Write([]byte(msg)); err != nil {
			return err
		}
		if err := w.Close(); err != nil {
			return err
		}
		return c.Quit()
	}
	// 587/25: STARTTLS (net/smtp включает его сам, если сервер поддерживает)
	if err := smtp.SendMail(addr, auth, envelope(s.From), []string{to}, []byte(msg)); err != nil {
		return fmt.Errorf("smtp: %w", err)
	}
	return nil
}

// envelope достаёт адрес из «Имя <addr>».
func envelope(from string) string {
	if i := strings.LastIndex(from, "<"); i >= 0 {
		return strings.TrimSuffix(from[i+1:], ">")
	}
	return from
}
