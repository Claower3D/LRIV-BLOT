package password

import "testing"

func TestHashVerify(t *testing.T) {
	h, err := Hash("Секретный пароль 123")
	if err != nil {
		t.Fatal(err)
	}
	if ok, _ := Verify("Секретный пароль 123", h); !ok {
		t.Fatal("correct password rejected")
	}
	if ok, _ := Verify("секретный пароль 123", h); ok {
		t.Fatal("wrong password accepted")
	}
	h2, _ := Hash("Секретный пароль 123")
	if h == h2 {
		t.Fatal("salt not random")
	}
}
